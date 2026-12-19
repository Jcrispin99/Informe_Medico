#!/bin/bash
# Prepara un VPS con CloudPanel y PostgreSQL para InfMen. Se ejecuta una vez, desde tu computadora:
#
#   herramientas/preparar-vps.sh root@SERVIDOR DOMINIO CORREO_DEL_ADMINISTRADOR [OTRO_DOMINIO]
#
# OTRO_DOMINIO lleva a DOMINIO. Repetirlo no cambia la base, las claves ni el sitio que ya existan.
# No toca los otros sitios. Después, publicar-vps.sh sube el programa.
set -euo pipefail
[ $# -ge 3 ] || { sed -n 's/^#   //p' "$0"; exit 1; }
for dato in "${@:2}"; do
  [[ "$dato" =~ ^[A-Za-z0-9._@-]+$ ]] || { echo "No es un dominio ni un correo válido: $dato"; exit 1; }
done

ssh "$1" bash -s -- "${@:2}" <<'REMOTO'
set -euo pipefail
umask 077
cd /
dominio=$1 correo=$2 otro=${3:-}
al_azar() { openssl rand -hex "$1"; }
paso() { echo "== $1"; }

paso "Cuenta del sistema, sin clave ni entrada"
id infmen >/dev/null 2>&1 || useradd --system --no-create-home --home-dir /nonexistent --shell /usr/sbin/nologin infmen
install -d -m 755 /opt/infmen /opt/infmen/versiones
install -d -m 700 /opt/infmen/respaldos /etc/infmen

paso "Base de datos: solo entra la cuenta infmen de este servidor, sin clave"
pg() { runuser -u postgres -- psql -v ON_ERROR_STOP=1 -qAt -c "$1" </dev/null; }
[ "$(pg "select 1 from pg_roles where rolname = 'infmen'")" = 1 ] || pg "create role infmen login connection limit 20"
# El idioma ordena los nombres en español. No se puede cambiar después.
[ "$(pg "select 1 from pg_database where datname = 'infmen'")" = 1 ] ||
  pg "create database infmen owner infmen encoding 'UTF8' locale_provider icu icu_locale 'es' template template0"
pg "revoke all on database infmen from public"

paso "Configuración, que solo lee root"
if [ ! -e /etc/infmen/infmen.env ]; then
  # Solo la primera vez: después, quien administra cambia su clave y borra este archivo.
  cat >/etc/infmen/admin-inicial.env <<FIN
AdminInicial__Nombre=Administrador
AdminInicial__Correo=$correo
AdminInicial__Clave=$(al_azar 10)
FIN
  cat >/etc/infmen/infmen.env <<FIN
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://127.0.0.1:8120
ConnectionStrings__InfMen="Host=/var/run/postgresql;Database=infmen;Username=infmen;Maximum Pool Size=10"
Sesion__Clave=$(al_azar 32)
FIN
fi

paso "Servicio"
cat >/etc/systemd/system/infmen.service <<'FIN'
[Unit]
Description=InfMen, reporte mensual de salud ocupacional
After=network.target postgresql.service
Wants=postgresql.service

[Service]
User=infmen
Group=infmen
WorkingDirectory=/opt/infmen/actual
EnvironmentFile=/etc/infmen/infmen.env
ExecStart=/opt/infmen/actual/InfMen.Api
Restart=on-failure
RestartSec=5
# Comparte el servidor con otros sitios: si se pasa, se reinicia solo InfMen.
MemoryMax=600M
UMask=0077
NoNewPrivileges=true
ProtectSystem=strict
ProtectHome=true
PrivateTmp=true
PrivateDevices=true
CapabilityBoundingSet=

[Install]
WantedBy=multi-user.target
FIN
chmod 644 /etc/systemd/system/infmen.service
systemctl daemon-reload

paso "Sitio $dominio en CloudPanel"
[ -e "/etc/nginx/sites-enabled/$dominio.conf" ] ||
  clpctl site:add:reverse-proxy --domainName="$dominio" --reverseProxyUrl='http://127.0.0.1:8121' --siteUser=infmen-web --siteUserPassword="$(al_azar 16)" </dev/null

paso "Límite de intentos para entrar${otro:+, y $otro lleva a $dominio}"
conf=/etc/nginx/sites-enabled/infmen.conf
antes=$(mktemp); [ ! -e $conf ] || cp $conf "$antes"
cat >$conf <<'FIN'
# Lo escribe preparar-vps.sh. Va aparte del sitio para que CloudPanel no lo pise.
# Cloudflare dice quién es cada visita. Solo cuentan los POST: son los intentos de entrar.
map $http_cf_connecting_ip $infmen_visita { "" $remote_addr; default $http_cf_connecting_ip; }
map $request_method $infmen_intento { POST $infmen_visita; default ""; }
map $request_method $infmen_intentos { POST todos; default ""; }
limit_req_zone $infmen_intento zone=infmen_visita:1m rate=10r/m;
limit_req_zone $infmen_intentos zone=infmen_todos:1m rate=60r/m;

server {
  listen 127.0.0.1:8121;
  proxy_http_version 1.1;
  proxy_set_header Connection "";
  proxy_set_header Host $host;

  location / { proxy_pass http://127.0.0.1:8120; }

  location ~* ^/api/sesion/?$ {
    limit_req zone=infmen_visita burst=10 nodelay;
    limit_req zone=infmen_todos burst=30 nodelay;
    limit_req_status 429;
    proxy_pass http://127.0.0.1:8120;
  }
}
FIN
[ -z "$otro" ] || cat >>$conf <<FIN

server {
  listen 80;
  listen [::]:80;
  listen 443 ssl;
  listen [::]:443 ssl;
  server_name $otro;
  ssl_certificate /etc/nginx/ssl-certificates/$dominio.crt;
  ssl_certificate_key /etc/nginx/ssl-certificates/$dominio.key;
  return 301 https://$dominio\$request_uri;
}
FIN
chmod 644 $conf
if ! nginx -t 2>/dev/null; then
  nginx -t || true
  if [ -s "$antes" ]; then cp "$antes" $conf; else rm $conf; fi
  echo "nginx no acepta la configuración. Quedó como estaba."; exit 1
fi
rm "$antes"
systemctl reload nginx

echo "Listo. Ahora publica con: herramientas/publicar-vps.sh"
[ ! -e /etc/infmen/admin-inicial.env ] || echo "La primera clave del administrador está en el servidor, en /etc/infmen/admin-inicial.env"
REMOTO
