#!/bin/bash

trap 'echo "Error: Installation failed"; exit 1' ERR

DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
USR="$(whoami)"

echo "Validating environment..."
if [[ ! -f "$DIR/.env" ]]; then
    echo "Error: .env missing"
    exit 1
fi

MANGA_PATH=$(grep -E '^DIR=' "$DIR/.env" | head -n 1 | cut -d '=' -f2- | tr -d '\r' || true)

if [[ ! -d "$MANGA_PATH" ]]; then
    echo "Error: Manga Path not valid"
    exit 1
fi

echo "Updating package lists..."
sudo apt-get update -y > /dev/null

echo "Checking .NET 10 ASP runtime..."
if ! dotnet --list-runtimes 2>/dev/null | grep -q "Microsoft.AspNetCore.App 10.0"; then
    echo "Installing .NET 10 ASP runtime..."
    wget -q https://packages.microsoft.com/config/debian/13/packages-microsoft-prod.deb -O packages-microsoft-prod.deb > /dev/null
    sudo DEBIAN_FRONTEND=noninteractive dpkg -i packages-microsoft-prod.deb > /dev/null
    rm packages-microsoft-prod.deb > /dev/null
    sudo apt-get update -y > /dev/null
    sudo apt-get install -y aspnetcore-runtime-10.0 > /dev/null
else
    echo ".NET 10 ASP installed, skipping."
fi

echo "Checking MySQL installation..."
NEEDS_MYSQL_INSTALL=false
IS_FRESH_INSTALL=false

if ! command -v mysql &> /dev/null; then
    NEEDS_MYSQL_INSTALL=true
    IS_FRESH_INSTALL=true
else
    if mysql --version | grep -qi "mariadb"; then
        NEEDS_MYSQL_INSTALL=true
    else
        MYSQL_VER=$(mysql --version | grep -oE '[0-9]+\.[0-9]+\.[0-9]+' | head -n 1)
        if [[ -n "$MYSQL_VER" ]] && ! dpkg --compare-versions "$MYSQL_VER" ge "9.7.0"; then
            NEEDS_MYSQL_INSTALL=true
        fi
    fi
fi

if [ "$NEEDS_MYSQL_INSTALL" = true ]; then
    if [ "$IS_FRESH_INSTALL" = false ]; then
        read -p "Existing MariaDB or outdated MySQL installation detected. Update to MySQL 9.7 LTS (used by RakuHon)? (y/n): " confirm_update
        if [[ "$confirm_update" != "y" && "$confirm_update" != "Y" ]]; then
            echo "Skipping MySQL update, this voids support when issues with it arise."
            NEEDS_MYSQL_INSTALL=false
        fi
    fi

    if [ "$NEEDS_MYSQL_INSTALL" = true ]; then
        echo "Installing MySQL 9.7 LTS..."
        export DEBIAN_FRONTEND=noninteractive
        sudo apt-get install -y wget gnupg lsb-release > /dev/null

        MYSQL_APT=$(wget -qO- https://dev.mysql.com/downloads/repo/apt/ | grep -oE "mysql-apt-config_[0-9.]+-[0-9]+_all\.deb" | head -1)
        wget -q "https://dev.mysql.com/get/${MYSQL_APT}" -O mysql-apt-config.deb > /dev/null

        echo "mysql-apt-config mysql-apt-config/select-server select mysql-9.7-lts" | sudo debconf-set-selections > /dev/null
        sudo DEBIAN_FRONTEND=noninteractive dpkg -i mysql-apt-config.deb > /dev/null
        rm mysql-apt-config.deb > /dev/null

        sudo apt-get update -y > /dev/null
        sudo DEBIAN_FRONTEND=noninteractive apt-get install -y mysql-server > /dev/null

        if [ "$IS_FRESH_INSTALL" = true ]; then
            echo "Configuring fresh MySQL installation..."
            sudo mkdir -p /etc/mysql/mysql.conf.d > /dev/null
            cat <<EOF | sudo tee /etc/mysql/mysql.conf.d/bind-address.cnf > /dev/null
[mysqld]
bind-address = 127.0.0.1
mysqlx-bind-address = 127.0.0.1
EOF
            sudo systemctl restart mysql > /dev/null
        fi
    fi
fi

echo "Ensuring MySQL service is running..."
sudo systemctl enable --now mysql > /dev/null

echo "Provisioning RakuHon database and user..."
sudo mysql -e "CREATE USER IF NOT EXISTS 'rakuhon'@'127.0.0.1' IDENTIFIED BY 'rakuhon';" > /dev/null
sudo mysql -e "CREATE DATABASE IF NOT EXISTS rakuhon;" > /dev/null
sudo mysql -e "GRANT ALL PRIVILEGES ON rakuhon.* TO 'rakuhon'@'127.0.0.1';" > /dev/null
sudo mysql -e "FLUSH PRIVILEGES;" > /dev/null

read -p "Do you wish to install RakuHon Server as a System Service? (y/n): " confirm_service

if [[ "$confirm_service" == "y" || "$confirm_service" == "Y" ]]; then
    echo "Configuring RakuHon systemd service..."
    cat <<EOF | sudo tee /etc/systemd/system/rakuhon.service > /dev/null
[Unit]
Description=RakuHon.Server
After=network.target network-online.target
Requires=network-online.target

[Service]
Type=simple
User=$USR
Group=$USR
WorkingDirectory=$DIR
ExecStart=$DIR/RakuHon.Server
TimeoutStopSec=5s

[Install]
WantedBy=multi-user.target
EOF
    sudo systemctl daemon-reload > /dev/null
    sudo systemctl enable --now rakuhon.service > /dev/null
else
    echo "Skipping service installation."
fi

echo "Installed RakuHon and its Dependencies"