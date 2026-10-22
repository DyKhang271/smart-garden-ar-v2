#!/bin/sh
set -eu
# Copy Windows bind files into Linux tmpfs so ownership/mode really apply.
cp /bootstrap/mosquitto.conf /mosquitto/config/mosquitto.conf
cp /bootstrap/acl /mosquitto/config/acl
cp /bootstrap-passwd /mosquitto/config/passwd
# Optional TLS listener: only when infra/mosquitto/make-certs.sh has produced a server cert.
if [ -f /bootstrap-certs/server.crt ] && [ -f /bootstrap-certs/server.key ] && [ -f /bootstrap-certs/ca.crt ]; then
  mkdir -p /mosquitto/config/certs
  cp /bootstrap-certs/ca.crt /bootstrap-certs/server.crt /bootstrap-certs/server.key /mosquitto/config/certs/
  chmod 0600 /mosquitto/config/certs/server.key
  cat >> /mosquitto/config/mosquitto.conf <<'EOF'

listener 8883
cafile /mosquitto/config/certs/ca.crt
certfile /mosquitto/config/certs/server.crt
keyfile /mosquitto/config/certs/server.key
tls_version tlsv1.2
EOF
  echo "mosquitto: TLS listener 8883 enabled"
fi
chown -R mosquitto:mosquitto /mosquitto/config
chmod 0700 /mosquitto/config
chmod 0600 /mosquitto/config/passwd
exec /docker-entrypoint.sh /usr/sbin/mosquitto -c /mosquitto/config/mosquitto.conf
