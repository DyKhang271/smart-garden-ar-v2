database_targets() {
  local py="${PYTHON:-python3}"
  if [[ -z "${PYTHON:-}" ]] && ! "$py" -c 'import sys; sys.exit(sys.version_info < (3, 8))' >/dev/null 2>&1; then
    py=python
  fi
  "$py" "$here/database_target.py"
}
