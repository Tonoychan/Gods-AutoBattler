#!/bin/bash
# The server's ~/deploy.sh (a copy, kept here): run by GitHub's "Server deploy" workflow, whose key may run only this.
# SSH_ORIGINAL_COMMAND (or the arguments): "<branch> [dev|staging|both]", default both.
#   dev:     only the Dev game server (world-dev); the testers' server keeps running as it is
#   staging: the testers' game server, the admin page and Caddy
#   both:    everything
set -euo pipefail
read -r B T <<< "${SSH_ORIGINAL_COMMAND:-${1:-feature/world-map} ${2:-both}}"
T="${T:-both}"
[[ "$B" =~ ^[A-Za-z0-9._/-]+$ ]] || { echo "bad branch name"; exit 2; }
case "$T" in dev) S="world-dev" ;; staging) S="world admin caddy" ;; both) S="" ;; *) echo "bad target: dev, staging or both"; exit 2 ;; esac
cd ~/gods
git fetch -q origin "$B"
git checkout -q -B "$B" "origin/$B"
echo "Deploying $B to $T at $(git log --oneline -1)"
dc() { docker compose -f deploy/docker-compose.yml --env-file deploy/.env "$@" 2>&1 | grep -v "^ *#" | tail -8; }
if [ "$T" = "dev" ]; then
  # the image both game servers use is built by "world"; --no-deps: the testers' containers are never restarted for Dev
  dc build world
  dc up -d --no-deps world-dev
else
  # shellcheck disable=SC2086
  dc up -d --build $S
fi
ok() { [[ "$(curl -sf "$1" || true)" == *"$2"* ]]; }
for i in $(seq 1 30); do
  good=1
  if [ "$T" != "staging" ]; then ok https://dev-api.godsautobattler.duckdns.org/health postgres || good=0; fi
  if [ "$T" != "dev" ]; then ok https://staging-api.godsautobattler.duckdns.org/health postgres || good=0; ok https://admin.godsautobattler.duckdns.org/health ok || good=0; fi
  if [ $good = 1 ]; then echo "Healthy ($T)"; docker ps --format "{{.Names}}: {{.Status}}"; exit 0; fi
  sleep 5
done
echo "Servers did not come back healthy ($T)"; docker ps -a --format "{{.Names}}: {{.Status}}"; docker logs --tail 30 gods-world-1; docker logs --tail 30 gods-world-dev-1; exit 1
