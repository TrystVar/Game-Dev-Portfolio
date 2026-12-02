#!/usr/bin/env bash
# One-time setup for a fresh Ubuntu 24.04 VPS. Run with sudo as your existing sudo user
# (it keeps its password), or as root. A missing user is created without a password.
# Set NOPASSWD_SUDO=1 only if you want passwordless sudo.
#   sudo ADMIN_USER=parsa ADMIN_PUBKEY="ssh-ed25519 AAAA... comment" bash setup-server.sh
# ADMIN_PUBKEY may be omitted if root already has it in /root/.ssh/authorized_keys (it is copied).
# Safe to re-run. SSH password and root login are disabled only after a key is confirmed for ADMIN_USER.
set -euo pipefail

ADMIN_USER="${ADMIN_USER:-parsa}"
ADMIN_PUBKEY="${ADMIN_PUBKEY:-}"
NOPASSWD_SUDO="${NOPASSWD_SUDO:-0}"

[ "$(id -u)" -eq 0 ] || { echo "Run as root." >&2; exit 1; }
. /etc/os-release
[ "$ID" = "ubuntu" ] || { echo "Ubuntu only (found $ID)." >&2; exit 1; }

export DEBIAN_FRONTEND=noninteractive

echo "==> Updating packages"
apt-get update -y
apt-get upgrade -y
apt-get install -y ca-certificates curl gnupg ufw fail2ban unattended-upgrades git

echo "==> Admin user: $ADMIN_USER"
if ! id "$ADMIN_USER" >/dev/null 2>&1; then
  adduser --disabled-password --gecos "" "$ADMIN_USER"
fi
usermod -aG sudo "$ADMIN_USER"
install -d -m 700 -o "$ADMIN_USER" -g "$ADMIN_USER" "/home/$ADMIN_USER/.ssh"
AK="/home/$ADMIN_USER/.ssh/authorized_keys"
touch "$AK"
if [ -n "$ADMIN_PUBKEY" ]; then
  grep -qxF "$ADMIN_PUBKEY" "$AK" || echo "$ADMIN_PUBKEY" >> "$AK"
elif [ -s /root/.ssh/authorized_keys ]; then
  cat /root/.ssh/authorized_keys >> "$AK"
  sort -u -o "$AK" "$AK"
fi
chown "$ADMIN_USER:$ADMIN_USER" "$AK"
chmod 600 "$AK"

# An existing user keeps its password and normal sudo. Passwordless sudo is opt-in (NOPASSWD_SUDO=1).
if [ "$NOPASSWD_SUDO" = "1" ]; then
  echo "$ADMIN_USER ALL=(ALL) NOPASSWD:ALL" > "/etc/sudoers.d/90-$ADMIN_USER"
  chmod 440 "/etc/sudoers.d/90-$ADMIN_USER"
  visudo -cf "/etc/sudoers.d/90-$ADMIN_USER" >/dev/null
fi

echo "==> Firewall (SSH only; Cloudflare Tunnel connects outbound)"
ufw default deny incoming
ufw default allow outgoing
ufw allow OpenSSH
ufw --force enable

echo "==> Automatic security updates and fail2ban"
cat > /etc/apt/apt.conf.d/20auto-upgrades <<'EOF'
APT::Periodic::Update-Package-Lists "1";
APT::Periodic::Unattended-Upgrade "1";
EOF
systemctl enable --now fail2ban

echo "==> Docker Engine and compose plugin"
if ! command -v docker >/dev/null 2>&1; then
  install -m 0755 -d /etc/apt/keyrings
  curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
  chmod a+r /etc/apt/keyrings/docker.asc
  echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu $VERSION_CODENAME stable" \
    > /etc/apt/sources.list.d/docker.list
  apt-get update -y
  apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
fi
systemctl enable --now docker
# Note: docker group membership is effectively root access for this user.
usermod -aG docker "$ADMIN_USER"

echo "==> SSH hardening"
if [ -s "$AK" ]; then
  # 00- prefix: sshd uses the first value it sees, so this beats cloud-init's 50-cloud-init.conf.
  cat > /etc/ssh/sshd_config.d/00-hardening.conf <<'EOF'
PermitRootLogin no
PasswordAuthentication no
KbdInteractiveAuthentication no
PubkeyAuthentication yes
EOF
  mkdir -p /run/sshd   # missing until sshd first runs (socket-activated on 24.04); sshd -t needs it
  sshd -t
  systemctl restart ssh
  echo "SSH hardened: root login and passwords are now disabled."
else
  echo "WARNING: no key found for $ADMIN_USER; SSH hardening SKIPPED. Re-run with ADMIN_PUBKEY set." >&2
fi

cat <<EOF

Done. Before closing this session, open a NEW terminal and check:
  ssh $ADMIN_USER@<server-ip>
  docker run --rm hello-world     (after logging in as $ADMIN_USER)
Next: clone the repo, copy content/ and content-swe/, then docker compose -f deploy/compose.yaml up -d --build
EOF
