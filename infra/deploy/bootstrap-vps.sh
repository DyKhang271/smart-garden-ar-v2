#!/usr/bin/env bash
# Phương án A: one-time Ubuntu LTS VPS preparation (idempotent). Run as root; each block can be run by hand.
# Usage: DEPLOY_USER=garden DEPLOY_PUBKEY="ssh-ed25519 AAAA... you@laptop" bash bootstrap-vps.sh
set -euo pipefail
user="${DEPLOY_USER:-garden}"
pubkey="${DEPLOY_PUBKEY:?set DEPLOY_PUBKEY to your SSH public key}"

# 1. Deploy user with SSH key only.
id "$user" >/dev/null 2>&1 || adduser --disabled-password --gecos "" "$user"
install -d -m 700 -o "$user" -g "$user" "/home/$user/.ssh"
grep -qxF "$pubkey" "/home/$user/.ssh/authorized_keys" 2>/dev/null || echo "$pubkey" >> "/home/$user/.ssh/authorized_keys"
chown "$user:$user" "/home/$user/.ssh/authorized_keys"; chmod 600 "/home/$user/.ssh/authorized_keys"
cat > /etc/ssh/sshd_config.d/90-smart-garden.conf <<'EOF'
PasswordAuthentication no
KbdInteractiveAuthentication no
PermitRootLogin prohibit-password
EOF
systemctl reload ssh || systemctl reload sshd

# 2. Firewall: only SSH, HTTP(S) for Caddy, MQTT TLS.
apt-get update -y
apt-get install -y ufw fail2ban ca-certificates curl git python3-pip python3-venv
ufw default deny incoming
ufw default allow outgoing
for port in 22/tcp 80/tcp 443/tcp 8883/tcp; do ufw allow "$port"; done
ufw --force enable

# 3. Docker Engine + compose plugin (official apt repository).
if ! command -v docker >/dev/null; then
  install -m 0755 -d /etc/apt/keyrings
  curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
  chmod a+r /etc/apt/keyrings/docker.asc
  . /etc/os-release
  echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu $VERSION_CODENAME stable" \
    > /etc/apt/sources.list.d/docker.list
  apt-get update -y
  apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
fi
usermod -aG docker "$user"
# Docker publishes ports through iptables and bypasses ufw: compose.prod publishes only 80/443/8883.
systemctl enable --now fail2ban
echo "VPS ready: log in as $user, clone the repo to /opt/smart-garden, copy infra/.env, run infra/deploy/deploy.sh"
