#!/bin/sh
set -eu
umask 077
# ACL contract fixes backend's username. Do not silently generate unusable auth.
[ "$MQTT_BACKEND_USER" = backend ] || { echo 'MQTT_BACKEND_USER must be backend' >&2; exit 1; }
tmp=/output/passwd.new
trap 'rm -f "$tmp"' EXIT
mosquitto_passwd -b -c "$tmp" "$MQTT_BACKEND_USER" "$MQTT_BACKEND_PASSWORD"
old_ifs=$IFS
IFS=,
for pair in $MQTT_DEVICE_CREDENTIALS; do
    user=${pair%%:*}
    password=${pair#*:}
    case "$user" in backend|*[!a-z0-9-]*|'') echo 'Invalid device username' >&2; exit 1;; esac
    [ "${#user}" -ge 3 ] && [ "${#user}" -le 32 ] && [ "$password" != "$pair" ] && [ -n "$password" ]
    mosquitto_passwd -b "$tmp" "$user" "$password"
done
IFS=$old_ifs
chown mosquitto:mosquitto "$tmp"
chmod 0600 "$tmp"
mv "$tmp" /output/passwd
echo 'Password file generated (credentials omitted). Restart broker after rotation.'
