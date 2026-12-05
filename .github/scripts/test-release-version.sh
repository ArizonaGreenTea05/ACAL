#!/usr/bin/env bash
# Tests release-version.sh. Run: bash .github/scripts/test-release-version.sh
cd "$(dirname "$0")"
fail=0

check() { # check <tag> <expected version, or "invalid">
  local out
  if out=$(bash ./release-version.sh "$1" 2>/dev/null); then :; else out="invalid"; fi
  if [[ "$out" == "$2" ]]; then echo "ok   '$1' -> $out"; else echo "FAIL '$1' -> $out (expected $2)"; fail=1; fi
}

check v1.4.4 1.4.4
check 1.4.4 1.4.4
check v1.4 1.4
check v1.4.4.2 1.4.4.2
check v1.5.0-rc.1 1.5.0-rc.1
check v1.5.0+build.7 1.5.0+build.7
check v10.20.30 10.20.30
check latest invalid
check v1 invalid
check vv1.4 invalid
check V1.4 invalid
check "" invalid
check v1.4.x invalid
check "v1.4 " invalid
check "release-1.4" invalid
check v1.4.4.2.1 invalid
check "v1.4.4-" invalid
check "v1.4.4; rm -rf /" invalid
exit $fail
