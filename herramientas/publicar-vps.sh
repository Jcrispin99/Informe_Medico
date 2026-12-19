#!/bin/bash
# Publica en el VPS la versión que está en GitHub, rama main. Antes, una vez: preparar-vps.sh.
#
#   herramientas/publicar-vps.sh root@SERVIDOR
#
# Compila en esta computadora, así que el servidor no necesita .NET ni Node. Respalda la base antes de actualizarla.
# Si la versión nueva no responde, vuelve a poner la anterior.
set -euo pipefail
[ $# -eq 1 ] || { sed -n 's/^#   //p' "$0"; exit 1; }
servidor=$1
repositorio=$(git -C "$(dirname "$0")/.." remote get-url origin)
carpeta=$(mktemp -d)
trap 'rm -rf "$carpeta"' EXIT

git clone -q --depth 1 --branch main "$repositorio" "$carpeta/codigo"
version=$(git -C "$carpeta/codigo" log -1 --format=%cd-%h --date=format:%Y%m%d-%H%M%S)
echo "== Compila $version"
dotnet publish "$carpeta/codigo/src/InfMen.Api" -c Release -r linux-x64 --self-contained -o "$carpeta/$version" -v quiet --nologo

echo "== Sube"
COPYFILE_DISABLE=1 tar --no-xattrs -C "$carpeta/$version" -czf - . | ssh "$servidor" "set -e
  cd /opt/infmen/versiones
  rm -rf subiendo
  mkdir subiendo
  tar -xzf - -C subiendo --no-same-owner
  chmod -R u=rwX,go=rX subiendo
  chmod 755 subiendo/InfMen.Api
  [ -e $version ] || mv subiendo $version
  rm -rf subiendo"

ssh "$servidor" bash -s -- "$version" <<'REMOTO'
set -euo pipefail
cd /opt/infmen
version=$1
anterior=$(readlink actual || true)

echo "== Respalda y actualiza la base"
(umask 077; runuser -u postgres -- pg_dump -Fc infmen </dev/null >"respaldos/antes-de-$version.dump")
systemd-run --quiet --pipe --wait --collect -p User=infmen -p WorkingDirectory="$PWD/versiones/$version" \
  -p EnvironmentFile=/etc/infmen/infmen.env -p EnvironmentFile=-/etc/infmen/admin-inicial.env \
  "$PWD/versiones/$version/InfMen.Api" preparar-bd </dev/null

poner() { ln -sfn "$1" actual; systemctl restart infmen; }
codigo() { curl -s -o /dev/null -w '%{http_code}' "http://127.0.0.1:8120$1" || true; }
responde() {
  for _ in $(seq 40); do
    if [ "$(codigo /)" = 200 ] && [ "$(codigo /api/sesion)" = 401 ]; then return 0; fi
    sleep 1
  done
  return 1
}
echo "== Pone la versión nueva"
poner "versiones/$version"
if ! responde; then
  journalctl -u infmen -n 30 --no-pager
  [ -z "$anterior" ] || poner "$anterior"
  echo "La versión nueva no responde.${anterior:+ Quedó puesta la anterior.}"
  exit 1
fi
systemctl enable --quiet infmen

# Quedan las tres últimas versiones y los diez últimos respaldos.
{ ls -1d versiones/* | grep -vx "versiones/$version" || true; } | sort | head -n -2 | xargs -r rm -rf
ls -1 respaldos/*.dump | sort | head -n -10 | xargs -r rm -f
echo "Publicada $version"
REMOTO
