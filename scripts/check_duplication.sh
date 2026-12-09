#!/usr/bin/env bash
# Fails if duplicated code exceeds the threshold in .jscpd.json (see CODE_STANDARDS.md).
set -euo pipefail
cd "$(dirname "$0")/.."
npx --yes jscpd@4 --config .jscpd.json
