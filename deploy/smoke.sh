#!/usr/bin/env bash
# Smoke check against the running compose services (issue #73):
#   docker compose -f deploy/compose.yaml up -d --build --wait && deploy/smoke.sh && docker compose -f deploy/compose.yaml down
# Per site: / is 200, the fingerprinted CSS (gzip/br) is text/css and non-empty, an unknown slug is 404,
# and data-theme="light" appears on the SWE site only. Exits non-zero if any check fails.
set -u

GAME=${GAME_URL:-http://127.0.0.1:8080}
SWE=${SWE_URL:-http://127.0.0.1:8081}
fails=0

command -v curl >/dev/null || { echo "FAIL curl is not installed"; exit 1; }

pass() { echo "PASS $1"; }
fail() { echo "FAIL $1"; fails=$((fails + 1)); }

check_site() {
  local name=$1 base=$2 expect_light=$3 home status css tmp

  home=$(curl -sS --max-time 10 "$base/" 2>&1) || { fail "$name: / unreachable ($home)"; return; }
  status=$(curl -sS --max-time 10 -o /dev/null -w '%{http_code}' "$base/")
  [ "$status" = 200 ] && pass "$name: / is 200" || fail "$name: / returned $status, expected 200"

  css=$(printf '%s' "$home" | grep -oE 'href="[^"]*\.css[^"]*"' | head -n1 | sed -E 's/^href="//; s/"$//')
  if [ -z "$css" ]; then
    fail "$name: no stylesheet link found in /"
  else
    tmp=$(mktemp)
    status=$(curl -sS --max-time 10 -H 'Accept-Encoding: gzip, br' -o "$tmp" \
      -w '%{http_code} %{content_type} %{size_download}' "$base$css") || status="curl-error"
    read -r code ctype size <<<"$status"
    if [ "$code" = 200 ] && [[ "${ctype:-}" == text/css* ]] && [ "${size:-0}" -gt 0 ]; then
      pass "$name: $css is 200 text/css, $size bytes with gzip/br"
    else
      fail "$name: $css returned code=${code:-?} type=${ctype:-?} bytes=${size:-?}, expected 200 text/css non-empty"
    fi
    rm -f "$tmp"
  fi

  status=$(curl -sS --max-time 10 -o /dev/null -w '%{http_code}' "$base/projects/does-not-exist")
  [ "$status" = 404 ] && pass "$name: /projects/does-not-exist is 404" || fail "$name: unknown slug returned $status, expected 404"

  if printf '%s' "$home" | grep -q 'data-theme="light"'; then
    [ "$expect_light" = yes ] && pass "$name: data-theme=\"light\" present" || fail "$name: data-theme=\"light\" present, expected absent"
  else
    [ "$expect_light" = no ] && pass "$name: data-theme=\"light\" absent" || fail "$name: data-theme=\"light\" missing, expected present"
  fi
}

check_site game "$GAME" no
check_site swe "$SWE" yes

if [ "$fails" -eq 0 ]; then echo "Smoke check passed"; else echo "Smoke check FAILED ($fails)"; exit 1; fi
