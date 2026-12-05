#!/usr/bin/env bash
# Prints the build version for a release tag: strips one leading "v" and checks that the rest is a valid version.
# Accepts MAJOR.MINOR[.PATCH[.REVISION]] with optional -prerelease and +build suffix (e.g. v1.4, v1.4.4, 1.5.0-rc.1).
# Exits with 1 and an error message otherwise.
set -euo pipefail

tag="${1:-}"
version="${tag#v}"

if [[ ! "$version" =~ ^[0-9]+(\.[0-9]+){1,3}(-[0-9A-Za-z][0-9A-Za-z.-]*)?(\+[0-9A-Za-z][0-9A-Za-z.-]*)?$ ]]; then
  echo "::error title=Invalid release tag::Release tag '$tag' is not a valid version. Use a tag like v1.4.5 or 1.4.5 (optionally with a suffix such as -rc.1)." >&2
  exit 1
fi

echo "$version"
