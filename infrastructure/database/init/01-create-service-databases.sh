#!/bin/sh
# Database per Service: one database and one dedicated user per microservice.
# A service's credentials only grant access to its own database.
set -eu

create_db() {
  db="$1"; user="$2"; password="$3"
  echo "Creating database '$db' owned by '$user'"
  psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname postgres <<-SQL
    CREATE USER $user WITH PASSWORD '$password';
    CREATE DATABASE $db OWNER $user;
    REVOKE ALL ON DATABASE $db FROM PUBLIC;
    GRANT ALL PRIVILEGES ON DATABASE $db TO $user;
SQL
}

create_db supermarkets_db  supermarkets_user  "${SUPERMARKETS_DB_PASSWORD}"
create_db products_db      products_user      "${PRODUCTS_DB_PASSWORD}"
create_db prices_db        prices_user        "${PRICES_DB_PASSWORD}"
create_db shoppinglists_db shoppinglists_user "${SHOPPINGLISTS_DB_PASSWORD}"
