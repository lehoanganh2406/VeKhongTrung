#!/usr/bin/env bash
# Chạy MỘT LẦN trên máy EC2 Ubuntu 22.04/24.04 mới: cài Docker Engine + compose plugin, bật tường lửa.
#   scp server/deploy/ec2_setup.sh ubuntu@<IP>:~ && ssh ubuntu@<IP> 'bash ec2_setup.sh'
set -euo pipefail
sudo apt-get update -y
sudo apt-get install -y ca-certificates curl gnupg ufw
sudo install -m 0755 -d /etc/apt/keyrings
curl -fsSL https://download.docker.com/linux/ubuntu/gpg | sudo gpg --dearmor -o /etc/apt/keyrings/docker.gpg
sudo chmod a+r /etc/apt/keyrings/docker.gpg
echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.gpg] https://download.docker.com/linux/ubuntu $(. /etc/os-release && echo "$VERSION_CODENAME") stable" \
  | sudo tee /etc/apt/sources.list.d/docker.list >/dev/null
sudo apt-get update -y
sudo apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
sudo usermod -aG docker "$USER"
# Tường lửa trong máy (Security Group của AWS vẫn là lớp chính)
sudo ufw allow OpenSSH
sudo ufw allow 80/tcp
sudo ufw allow 443/tcp
sudo ufw allow 7350/tcp
sudo ufw --force enable
echo "Xong. Đăng xuất/đăng nhập lại để dùng docker không cần sudo."
