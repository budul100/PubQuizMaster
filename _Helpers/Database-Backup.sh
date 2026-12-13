#!/usr/bin/env bash
set -euo pipefail
umask 077

APPNAME="pubquizmaster"
DB_CONTAINER="pubquizmaster-db"
DB_USER="pubquizmaster"
DB_NAME="pubquizmaster"

TIMESTAMP=$(date +%Y%m%d_%H%M%S)
DB_FILENAME="${APPNAME}_${TIMESTAMP}.sql.gz"

HIDRIVE_PATH="hidrive:users/budul/Backups/PubQuizMaster"
BACKUP_DIR="/var/backups/pubquiz"
DB_FILE="${BACKUP_DIR}/${DB_FILENAME}"

# Make sure rclone finds its config even without HOME (systemd, Komodo hooks)
export RCLONE_CONFIG="${RCLONE_CONFIG:-/root/.config/rclone/rclone.conf}"

# Remove the partial local dump if anything fails before it is verified
PARTIAL=true
trap 'if [ "${PARTIAL}" = "true" ]; then rm -f "${DB_FILE}"; fi' EXIT

# Stack not running (first deploy, manual stop): nothing to protect, do not block the deploy
if [ "$(docker inspect -f '{{.State.Running}}' "${DB_CONTAINER}" 2>/dev/null || echo false)" != "true" ]; then
    echo "WARNING: ${DB_CONTAINER} is not running, skipping backup"
    PARTIAL=false
    exit 0
fi

mkdir -p "${BACKUP_DIR}"

echo "=== Running database backup ==="
# No -t here: a TTY would alter line endings and corrupt the dump
docker exec -i "${DB_CONTAINER}" pg_dump -U "${DB_USER}" "${DB_NAME}" | gzip > "${DB_FILE}"

gzip -t "${DB_FILE}"
if ! gzip -dc "${DB_FILE}" | tail -n 5 | grep -q "PostgreSQL database dump complete"; then
    echo "ERROR: database dump incomplete or empty" >&2
    exit 1
fi

# Dump verified, keep it locally even if the upload fails
PARTIAL=false

echo "=== Uploading to HiDrive ==="
rclone copy "${DB_FILE}" "${HIDRIVE_PATH}/"

echo "=== Cleaning up local backups older than 7 days ==="
find "${BACKUP_DIR}" -name "${APPNAME}_*.sql.gz" -mtime +7 -delete

echo "=== Cleaning up remote backups (keep last 3) ==="
rclone lsf "${HIDRIVE_PATH}/" --files-only --include "${APPNAME}_*.sql.gz" \
    | sort \
    | head -n -3 \
    | while read -r file; do
        rclone deletefile "${HIDRIVE_PATH}/${file}"
    done

echo "=== Done: ${DB_FILENAME} ==="