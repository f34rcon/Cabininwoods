#!/usr/bin/env bash
# Runs a headless Unity job for TerrainSandbox with resource guards so it can't starve the PC:
#   - hard RAM cap (cgroup MemoryMax, no swap): the kernel kills the job instead of the desktop
#   - VRAM watchdog: kills the job if total GPU memory use crosses a threshold (Linux has no hard VRAM cap)
#   - wall-clock timeout, CPU quota, low CPU/IO priority
#   - pre-flight refusal if the project is already open or the machine is short on RAM/VRAM
#
# Usage: Tools/unity-batch-guarded.sh <Namespace.Class.Method> [log-name]
#   e.g. Tools/unity-batch-guarded.sh RiverValley.EditorTools.RiverValleyBuilder.BuildAndRender riverbuild
# Tunables (environment): RAM_MAX (default 12G), VRAM_MAX_MB (11000), TIMEOUT_S (900), CPU_QUOTA (800%)
set -uo pipefail

METHOD="${1:?usage: $0 <Namespace.Class.Method> [log-name]}"
LOGNAME="${2:-batch}"
PROJECT="$(cd "$(dirname "$0")/.." && pwd)"
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/6000.6.11f1/Editor/Unity}"
RAM_MAX="${RAM_MAX:-12G}"
VRAM_MAX_MB="${VRAM_MAX_MB:-11000}"
TIMEOUT_S="${TIMEOUT_S:-900}"
CPU_QUOTA="${CPU_QUOTA:-800%}"
LOG="$PROJECT/Logs/$LOGNAME.log"
UNIT="unity-batch-$$"

die() { echo "[guard] $*" >&2; exit 2; }

# ---- pre-flight ----
if pgrep -f -- "-projectpath $PROJECT" >/dev/null || pgrep -f -- "-projectPath $PROJECT" >/dev/null; then
  die "another Unity instance has $PROJECT open; close it first"
fi
avail_kb=$(awk '/MemAvailable/ {print $2}' /proc/meminfo)
need_kb=$(( $(numfmt --from=iec "$RAM_MAX") / 1024 ))
(( avail_kb > need_kb )) || die "only $((avail_kb/1024)) MiB RAM available, job is allowed $RAM_MAX; free some memory first"
read -r gpu_used gpu_total < <(nvidia-smi --query-gpu=memory.used,memory.total --format=csv,noheader,nounits | tr -d ',' | head -1)
(( gpu_total - gpu_used > 3000 )) || die "only $((gpu_total-gpu_used)) MiB VRAM free; close GPU-heavy apps first"

echo "[guard] $METHOD | RAM cap $RAM_MAX | VRAM kill at ${VRAM_MAX_MB} MiB used (of $gpu_total) | timeout ${TIMEOUT_S}s | log $LOG"

# ---- launch inside its own cgroup scope (covers Unity's helper processes too) ----
systemd-run --user --scope --quiet --unit="$UNIT" \
  -p MemoryMax="$RAM_MAX" -p MemorySwapMax=0 -p CPUQuota="$CPU_QUOTA" \
  nice -n 10 ionice -c 3 timeout --kill-after=20 "$TIMEOUT_S" \
  "$UNITY" -batchmode -quit -force-vulkan -projectPath "$PROJECT" -executeMethod "$METHOD" -logFile "$LOG" &
JOB=$!

kill_job() { systemctl --user kill --signal=KILL "$UNIT.scope" 2>/dev/null; }
trap 'echo "[guard] interrupted, stopping job"; kill_job; exit 130' INT TERM

# ---- VRAM watchdog ----
peak=0
while kill -0 "$JOB" 2>/dev/null; do
  used=$(nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits | head -1 | tr -d ' ')
  (( used > peak )) && peak=$used
  if (( used > VRAM_MAX_MB )); then
    echo "[guard] VRAM ${used} MiB > ${VRAM_MAX_MB} MiB limit - killing job"
    kill_job; wait "$JOB" 2>/dev/null; exit 3
  fi
  sleep 2
done
wait "$JOB"; rc=$?
case $rc in
  0)   echo "[guard] done (exit 0), peak VRAM ${peak} MiB" ;;
  124) echo "[guard] TIMEOUT after ${TIMEOUT_S}s, job killed" ;;
  137) echo "[guard] job KILLED (likely hit the $RAM_MAX RAM cap or timeout kill), peak VRAM ${peak} MiB" ;;
  *)   echo "[guard] job exited with $rc, peak VRAM ${peak} MiB" ;;
esac
exit $rc
