#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p backups
docker compose -f docker-compose.prod.yml exec -T db pg_dump -U studentbus studentbus | gzip > "backups/studentbus_$(date +%F_%H%M).sql.gz"
find backups -name '*.sql.gz' -mtime +14 -delete
