#!/usr/bin/env bash
set -euo pipefail
umask 077

APPNAME="pubquizmaster"
CONTAINER="${APPNAME}-db"
DB_NAME="${APPNAME}"
DB_USER="${APPNAME}"

TIMESTAMP=$(date +%Y%m%d_%H%M%S)
DUMP_FILENAME="${APPNAME}_${TIMESTAMP}.sql.gz"

HIDRIVE_PATH="hidrive:users/budul/Backups/PubQuizMaster"
BACKUP_DIR="/var/backups/${APPNAME}"
DUMP_FILE="${BACKUP_DIR}/${DUMP_FILENAME}"

# Make sure rclone finds its config even without HOME (systemd, Komodo hooks)
export RCLONE_CONFIG="${RCLONE_CONFIG:-/root/.config/rclone/rclone.conf}"

PARTIAL=true

# On any exit: remove the partial local dump
cleanup() {
    if [ "${PARTIAL}" = "true" ]; then
        rm -f "${DUMP_FILE}"
    fi
}
trap cleanup EXIT

# Database container not running (first deploy): nothing to protect, do not block the deploy
if [ "$(docker inspect -f '{{.State.Running}}' "${CONTAINER}" 2>/dev/null || echo false)" != "true" ]; then
    echo "WARNING: ${CONTAINER} is not running, skipping backup"
    PARTIAL=false
    exit 0
fi

mkdir -p "${BACKUP_DIR}"

echo "=== Running database backup ==="

# pg_dump is consistent on a live database, the container keeps running
# No -t here: a TTY would alter line endings and corrupt the dump
docker exec "${CONTAINER}" pg_dump -U "${DB_USER}" -d "${DB_NAME}" | gzip > "${DUMP_FILE}"

gzip -t "${DUMP_FILE}"
if ! zcat "${DUMP_FILE}" | tail -n 20 | grep "PostgreSQL database dump complete" > /dev/null; then
    echo "ERROR: dump is incomplete: ${DUMP_FILENAME}" >&2
    exit 1
fi

# Dump verified, keep it locally even if the upload fails
PARTIAL=false

echo "=== Uploading to HiDrive ==="
rclone copy "${DUMP_FILE}" "${HIDRIVE_PATH}/"

echo "=== Cleaning up local backups older than 7 days ==="
find "${BACKUP_DIR}" -name "${APPNAME}_*.sql.gz" -mtime +7 -delete

echo "=== Cleaning up remote backups (keep last 3) ==="
rclone lsf "${HIDRIVE_PATH}/" --files-only --include "${APPNAME}_*.sql.gz" \
    | sort \
    | head -n -3 \
    | while read -r file; do
        rclone deletefile "${HIDRIVE_PATH}/${file}"
    done

echo "=== Done: ${DUMP_FILENAME} ==="
