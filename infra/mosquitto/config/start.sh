#!/bin/sh
set -eu
# Copy Windows bind files into Linux tmpfs so ownership/mode really apply.
cp /bootstrap/mosquitto.conf /mosquitto/config/mosquitto.conf
cp /bootstrap/acl /mosquitto/config/acl
cp /bootstrap-passwd /mosquitto/config/passwd
chown -R mosquitto:mosquitto /mosquitto/config
chmod 0700 /mosquitto/config
chmod 0600 /mosquitto/config/passwd
exec /docker-entrypoint.sh /usr/sbin/mosquitto -c /mosquitto/config/mosquitto.conf
