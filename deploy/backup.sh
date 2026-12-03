#!/usr/bin/env bash
# Archives content/ and content-swe/ (including both CV PDFs in files/) with date-stamped rotation.
#   deploy/backup.sh [dest_dir]          default dest: $HOME/portfolio-backups, keeps the newest 14
# Cron example (daily 03:15; run mkdir -p ~/portfolio-backups first):  15 3 * * * /path/to/repo/deploy/backup.sh >>$HOME/portfolio-backups/backup.log 2>&1
# Copy dest_dir off the machine too (e.g. rclone to a cloud drive); a backup on the same disk is not enough.
set -euo pipefail

REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DEST="${1:-$HOME/portfolio-backups}"
KEEP="${KEEP:-14}"
STAMP="$(date +%Y-%m-%d_%H%M%S)"
OUT="$DEST/portfolio-content-$STAMP.tar.gz"

for d in content content-swe; do
  [ -f "$REPO/$d/files/cv.pdf" ] || { echo "Missing $d/files/cv.pdf, aborting." >&2; exit 1; }
done

mkdir -p "$DEST"
tar -czf "$OUT.tmp" -C "$REPO" content content-swe
tar -tzf "$OUT.tmp" >/dev/null   # verify the archive reads back
mv "$OUT.tmp" "$OUT"
echo "Backup written: $OUT ($(du -h "$OUT" | cut -f1))"

# Rotate: keep the newest $KEEP archives.
ls -1t "$DEST"/portfolio-content-*.tar.gz | tail -n +"$((KEEP + 1))" | xargs -r rm --
