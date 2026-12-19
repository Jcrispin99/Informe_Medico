#!/bin/bash
# Prueba la API publicada contra un PostgreSQL real y temporal, con la base creada igual que en el servidor.
# Crea su propio contenedor en un puerto libre y lo borra al terminar: no toca otros servidores ni bases.
#
# Con --abierta, al final deja la API encendida en http://localhost:5080/scalar para probarla a mano.
set -euo pipefail
cd "$(dirname "$0")/.."

carpeta=$(mktemp -d)
contenedor="infmen-prueba-$$"
api_pid=""
limpiar() {
  [ -z "$api_pid" ] || kill "$api_pid" 2>/dev/null || true
  docker rm -f "$contenedor" >/dev/null 2>&1 || true
  rm -rf "$carpeta"
}
trap limpiar EXIT
trap "exit 130" INT TERM

fallos=0
verificar() { # descripción, esperado, obtenido
  if [ "$2" = "$3" ]; then echo "  bien   $1"; else echo "  FALLA  $1: se esperaba «$2» y salió «$3»"; fallos=$((fallos + 1)); fi
}
esperar() { # segundos, descripción, comando...
  local limite=$((SECONDS + $1)) que=$2; shift 2
  until "$@" >/dev/null 2>&1; do
    [ $SECONDS -lt $limite ] || { echo "No respondió a tiempo: $que"; exit 1; }
    sleep 1
  done
}

POSTGRES_PASSWORD=$(openssl rand -hex 16); export POSTGRES_PASSWORD
docker run -d --name "$contenedor" --memory 1g --tmpfs /var/lib/postgresql/data \
  -e POSTGRES_PASSWORD -p 127.0.0.1::5432 postgres:16 >/dev/null
puerto_pg=$(docker port "$contenedor" 5432/tcp | head -1 | sed 's/.*://')
clave_bd=$(openssl rand -hex 16)
esperar 60 "PostgreSQL" docker exec "$contenedor" pg_isready -h 127.0.0.1
docker exec "$contenedor" psql -qU postgres -v ON_ERROR_STOP=1 -c "create role infmen login password '$clave_bd'" \
  -c "create database infmen owner infmen encoding 'UTF8' locale_provider icu icu_locale 'es' template template0"

INFMEN_PRUEBAS_POSTGRES="Host=127.0.0.1;Port=$puerto_pg;Username=postgres;Password=$POSTGRES_PASSWORD" \
  dotnet test tests/InfMen.Pruebas --nologo -v quiet >"$carpeta/pruebas.log" 2>&1 && pasan=si || pasan=no
[ $pasan = si ] || grep -E "FAIL|error" "$carpeta/pruebas.log" | head -20
verificar "las pruebas de la API pasan con PostgreSQL" "si" "$pasan"

dotnet publish src/InfMen.Api -c Release -o "$carpeta/api" -v quiet --nologo -p:SinWeb=true
cd "$carpeta/api"

puerto=$(python3 -c 'import socket; s=socket.socket(); s.bind(("127.0.0.1",0)); print(s.getsockname()[1])')
url="http://127.0.0.1:$puerto"
export ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS="$url"

salida=$(dotnet InfMen.Api.dll 2>&1 || true)
verificar "sin configurar, dice qué falta" "si" "$(grep -q 'Falta Sesion:Clave' <<<"$salida" && echo si || echo no)"

Sesion__Clave=$(openssl rand -hex 32); export Sesion__Clave
salida=$(dotnet InfMen.Api.dll preparar-bd 2>&1 || true)
verificar "sin conexión, dice qué falta" "si" "$(grep -q 'Falta ConnectionStrings:InfMen' <<<"$salida" && echo si || echo no)"
export ConnectionStrings__InfMen="Host=127.0.0.1;Port=$puerto_pg;Database=infmen;Username=infmen;Password=$clave_bd"
clave=$(openssl rand -hex 12)
export AdminInicial__Nombre="Administración" AdminInicial__Correo="admin@infmen.test" AdminInicial__Clave="$clave"
verificar "prepara la base" "Base de datos lista." "$(dotnet InfMen.Api.dll preparar-bd | tail -1)"
verificar "prepararla otra vez no falla" "Base de datos lista." "$(dotnet InfMen.Api.dll preparar-bd | tail -1)"

encender() { # entorno, dirección
  ASPNETCORE_ENVIRONMENT=$1 ASPNETCORE_URLS=$2 dotnet InfMen.Api.dll >"$carpeta/api.log" 2>&1 & api_pid=$!
  esperar 40 "la API" curl -s "$2/api/sesion"
  kill -0 "$api_pid" || { echo "El puerto de $2 ya está ocupado."; exit 1; }
}
encender Production "$url"

codigo() { curl -s -o /dev/null -w '%{http_code}' "$@"; }
campo() { python3 -c "import sys,json; d=json.load(sys.stdin); print($1)"; }
entrar() { curl -s -H 'content-type: application/json' -d "{\"correo\":\"$1@infmen.test\",\"clave\":\"$2\"}" "$url/api/sesion"; }

verificar "sin sesión no se ve el catálogo" 401 "$(codigo "$url/api/catalogo")"
verificar "clave incorrecta" "Correo o clave incorrectos." "$(entrar admin incorrecta | campo 'd["title"]')"
token=$(entrar ADMIN "$clave" | campo 'd["token"]')
verificar "reconoce quién entró, con tildes" "Administración Administrador" \
  "$(curl -s -H "Authorization: Bearer $token" "$url/api/sesion" | campo 'd["nombre"]+" "+d["rol"]')"
verificar "catálogo: secciones, indicadores, por médico, del titular" "11 71 41 30" \
  "$(curl -s -H "Authorization: Bearer $token" "$url/api/catalogo" | campo '(lambda i: f"{len(d)} {len(i)} {sum(x["llena"]=="CadaMedico" for x in i)} {sum(x["llena"]=="Titular" for x in i)}")([x for s in d for x in s["indicadores"]])')"

con_token=(-s -H "Authorization: Bearer $token" -H 'content-type: application/json')
ser() { con_token[2]="Authorization: Bearer $1"; } # desde aquí, los pedidos los hace esa persona
crear() { curl "${con_token[@]}" -d "$2" "$url/api/$1"; }
# Seis pedidos a la vez; {} cambia en cada uno. Resume los códigos: «1x201 5x409».
a_la_vez() { local ruta=$1 datos=$2; shift 2; seq 1 6 | xargs -P 6 -I{} curl "${con_token[@]}" "$@" -o /dev/null -w '%{http_code}\n' -d "$datos" "$url/api/$ruta" | sort | uniq -c | awk '{printf "%s%sx%s", s, $1, $2; s=" "}'; }

medico=$(crear usuarios '{"nombre":"Ana Ruiz","correo":"ana@infmen.test","rol":"Medico","clave":"clave-inicial-larga"}' | campo 'd["id"]')
verificar "seis empresas a la vez con el mismo RUC: entra una" "1x201 5x409" \
  "$(a_la_vez empresas '{"ruc":"20600000013","razonSocial":"Compañía Ñandú {}"}')"
empresa=$(curl "${con_token[@]}" "$url/api/empresas" | campo 'd[0]["id"]')
verificar "seis usuarios a la vez con el mismo correo: entra uno" "1x201 5x409" \
  "$(a_la_vez usuarios '{"nombre":"Luis {}","correo":"luis@infmen.test","rol":"Supervisor","clave":"clave-inicial-larga"}')"
crear "empresas/$empresa/medicos" "{\"medicoId\":$medico,\"desde\":\"2026-01-01\"}" >/dev/null
resultado=$(a_la_vez "empresas/$empresa/ordenes" "{\"numero\":\"OS-1\",\"fechaContratacion\":\"2026-01-01\",\"titularId\":$medico}")
verificar "seis órdenes a la vez con el mismo número: entra una y ninguna da error interno" "si" \
  "$([[ "$resultado" == 1x200* && "$resultado" != *x5* ]] && echo si || echo "$resultado")"
verificar "queda una orden, con su titular y con tildes" "1 Ana Ruiz Compañía Ñandú" \
  "$(curl "${con_token[@]}" "$url/api/empresas/$empresa" | campo '" ".join([str(len(d["ordenes"])), d["ordenes"][0]["titular"]["nombre"], d["razonSocial"][:-2]])')"
printf '\x89PNG\r\n\x1a\nprueba' >"$carpeta/logo.png"
verificar "sube el logo" 204 "$(codigo -X PUT -H "Authorization: Bearer $token" -F "archivo=@$carpeta/logo.png" "$url/api/empresas/$empresa/logo")"
verificar "devuelve el mismo logo" "si" "$(curl "${con_token[@]}" "$url/api/empresas/$empresa/logo" | cmp -s - "$carpeta/logo.png" && echo si || echo no)"
verificar "la lista trae la orden vigente y el logo" "Ana Ruiz True" \
  "$(curl "${con_token[@]}" "$url/api/empresas" | campo 'd[0]["ordenesVigentes"][0]["titular"]+" "+str(d[0]["tieneLogo"])')"

# El reporte de octubre, de principio a fin: lo abre Luis y lo llenan Ana, la titular, y Beto.
beto=$(crear usuarios '{"nombre":"Beto Núñez","correo":"beto@infmen.test","rol":"Medico","clave":"clave-inicial-larga"}' | campo 'd["id"]')
crear "empresas/$empresa/medicos" "{\"medicoId\":$beto,\"desde\":\"2026-01-01\"}" >/dev/null
de_luis=$(entrar luis clave-inicial-larga | campo 'd["token"]')
de_ana=$(entrar ana clave-inicial-larga | campo 'd["token"]')
de_beto=$(entrar beto clave-inicial-larga | campo 'd["token"]')

ser "$de_luis"
verificar "seis aperturas del mes a la vez: todas responden bien" "6x200" "$(a_la_vez reportes/abrir '{"mes":"2026-10"}')"
verificar "y queda un reporte con dos entregas" "1 2 Abierto" \
  "$(curl "${con_token[@]}" "$url/api/reportes?mes=2026-10" | campo '" ".join([str(len(d["reportes"])), str(len(d["reportes"][0]["entregas"])), d["reportes"][0]["estado"]])')"
reporte=$(curl "${con_token[@]}" "$url/api/reportes?mes=2026-10" | campo 'd["reportes"][0]["id"]')

entrega_de() { ser "$1"; curl "${con_token[@]}" "$url/api/entregas?mes=2026-10" | campo 'd[0]["id"]'; }
entrega_ana=$(entrega_de "$de_ana"); entrega_beto=$(entrega_de "$de_beto")
guardar() { ser "$1"; curl "${con_token[@]}" -X PUT -o /dev/null -w '%{http_code} ' -d "{\"valores\":[{\"codigo\":\"1.1.1\",\"cantidad\":$3}]}" "$url/api/entregas/$2/valores"; }
verificar "dos médicos guardan a la vez sin chocar" "200 200 " \
  "$(guardar "$de_ana" "$entrega_ana" 10 & guardar "$de_beto" "$entrega_beto" 15 & wait)"
ser "$de_ana"
resultado=$(a_la_vez "entregas/$entrega_ana/valores" '{"valores":[{"codigo":"1.1.2","cantidad":{}}]}' -X PUT)
verificar "un médico guarda en seis ventanas a la vez: ninguna da error interno" "si" \
  "$([[ "$resultado" == *x200* && "$resultado" != *x5* ]] && echo si || echo "$resultado")"

crear "entregas/$entrega_ana/sin-actividad" '{}' >/dev/null
curl "${con_token[@]}" -X PUT -o /dev/null -d '{"valores":[{"codigo":"1.1.2","cantidad":0},{"codigo":"0.2","cantidad":200},{"codigo":"5.10","cantidad":1,"detalle":"Señalización"}]}' "$url/api/entregas/$entrega_ana/valores"
verificar "envía la titular" Enviada "$(crear "entregas/$entrega_ana/enviar" '{}' | campo 'd["estado"]')"
ser "$de_beto"
crear "entregas/$entrega_beto/sin-actividad" '{}' >/dev/null
verificar "envía el otro médico" Enviada "$(crear "entregas/$entrega_beto/enviar" '{}' | campo 'd["estado"]')"

ser "$de_luis"
resultado=$(a_la_vez "reportes/$reporte/cerrar" '{}')
verificar "seis cierres a la vez: vale uno y ninguno da error interno" "si" \
  "$([[ "$resultado" == 1x200* && "$resultado" != *x5* ]] && echo si || echo "$resultado")"
verificar "el reporte suma lo de cada médico y no repite lo de la empresa" "Cerrado Luis 25 200 Señalización" \
  "$(curl "${con_token[@]}" "$url/api/reportes/$reporte" | campo '(lambda i: f"{d["estado"]} {d["cerradoPor"][:-2]} {i["1.1.1"]["total"]} {i["0.2"]["total"]} {i["5.10"]["partes"][0]["detalle"]}")({x["codigo"]: x for x in d["indicadores"]})')"
crear "reportes/$reporte/reabrir" '{"motivo":"Faltó un caso"}' >/dev/null
crear "reportes/$reporte/entregas/$entrega_beto/devolver" '{"motivo":"Revisa los aptos"}' >/dev/null
guardar "$de_beto" "$entrega_beto" 12 >/dev/null
ser "$de_luis"
verificar "el historial guarda el orden, el motivo y el cambio" "Abierto Enviada Enviada Cerrado Reabierto Devuelta ValorCambiado | Faltó un caso | Beto Núñez 15 12" \
  "$(curl "${con_token[@]}" "$url/api/reportes/$reporte/historial" | campo '" ".join(m["accion"] for m in d)+" | "+d[4]["motivo"]+" | "+" ".join([d[6]["quien"], d[6]["antes"], d[6]["despues"]])')"

# Otra orden de la misma empresa, con el mes ya abierto: tiene su reporte, y la empresa es la suma de los dos.
ser "$token"
crear "empresas/$empresa/ordenes" "{\"numero\":\"OS-2\",\"fechaContratacion\":\"2026-10-20\",\"titularId\":$beto}" >/dev/null
ser "$de_luis"
verificar "seis aperturas a la vez agregan la orden nueva" "6x200" "$(a_la_vez reportes/abrir '{"mes":"2026-10"}')"
verificar "y cada orden queda con un reporte y sus dos médicos" "OS-1 2 OS-2 2" \
  "$(curl "${con_token[@]}" "$url/api/reportes?mes=2026-10" | campo '" ".join(r["ordenNumero"]+" "+str(len(r["entregas"])) for r in d["reportes"])')"
ser "$de_beto"
entrega_nueva=$(curl "${con_token[@]}" "$url/api/entregas?mes=2026-10" | campo '[e["id"] for e in d if e["ordenNumero"] == "OS-2"][0]')
curl "${con_token[@]}" -X PUT -o /dev/null -d '{"valores":[{"codigo":"1.1.1","cantidad":5},{"codigo":"0.2","cantidad":50}]}' "$url/api/entregas/$entrega_nueva/valores"
ser "$de_luis"
verificar "la empresa suma sus dos órdenes" "OS-1 OS-2 27 250" \
  "$(curl "${con_token[@]}" "$url/api/reportes/empresa/$empresa?mes=2026-10" | campo '(lambda i: " ".join([o["numero"] for o in d["ordenes"]]+[str(i["1.1.1"]["total"]), str(i["0.2"]["total"])]))({x["codigo"]: x for x in d["indicadores"]})')"
de_la_empresa() { curl "${con_token[@]}" "$url/api/reportes/empresa/$empresa?mes=2026-10$1" | campo "$2"; }
orden_nueva=$(de_la_empresa "" '[o["id"] for o in d["ordenes"] if o["numero"] == "OS-2"][0]')
verificar "al elegir una orden se suma solo esa" "5 50 5/27" \
  "$(de_la_empresa "&ordenes=$orden_nueva" 'f"{d["cifras"]["examenes"]} {d["cifras"]["trabajadores"]} {d["meses"][-1]["elegidos"]}/{d["meses"][-1]["total"]}"')"
verificar "el tablero trae los exámenes de cada orden y las cifras de todas" "22 5 27 250" \
  "$(curl "${con_token[@]}" "$url/api/reportes?mes=2026-10" | campo '" ".join(str(x) for x in [*[r["examenes"] for r in d["reportes"]], d["cifras"]["examenes"], d["cifras"]["trabajadores"]])')"

# Una orden sin titular espera a que lo tenga. Beto atiende solo la suya, así que en la nueva no llena.
ser "$token"
empresa_ahora=$(crear "empresas/$empresa/ordenes" '{"numero":"OS-3","fechaContratacion":"2026-10-25"}')
de_empresa() { campo "$1" <<<"$empresa_ahora"; }
orden_2=$(de_empresa '[o["id"] for o in d["ordenes"] if o["numero"] == "OS-2"][0]')
orden_3=$(de_empresa '[o["id"] for o in d["ordenes"] if o["numero"] == "OS-3"][0]')
asignacion_beto=$(de_empresa "[m['id'] for m in d['medicos'] if m['medico']['id'] == $beto][0]")
verificar "la orden sin titular espera, y dice qué le falta" "OS-3 Titular" \
  "$(crear reportes/abrir '{"mes":"2026-10"}' | campo '" ".join(s["ordenNumero"]+" "+s["falta"] for s in d["sinReporte"])')"
curl "${con_token[@]}" -X PUT -o /dev/null -d "{\"ordenes\":[$orden_2]}" "$url/api/empresas/$empresa/medicos/$asignacion_beto"
curl "${con_token[@]}" -X PUT -o /dev/null -d "{\"numero\":\"OS-3\",\"fechaContratacion\":\"2026-10-25\",\"titularId\":$medico}" "$url/api/empresas/$empresa/ordenes/$orden_3"
verificar "con titular abre, solo con quien la atiende" "OS-1 2 OS-2 2 OS-3 1" \
  "$(crear reportes/abrir '{"mes":"2026-10"}' | campo '" ".join(r["ordenNumero"]+" "+str(len(r["entregas"])) for r in d["reportes"])')"
reporte_3=$(crear reportes/abrir '{"mes":"2026-10"}' | campo 'd["reportes"][2]["id"]')
ser "$de_beto"
verificar "y quien no la atiende no ve su reporte" "404" "$(curl "${con_token[@]}" -o /dev/null -w '%{http_code}' "$url/api/reportes/$reporte_3")"

# Con otro idioma en la base, la Ñ iría antes de «Nube» o después de «Zeta», y la Á al final.
ser "$token"
for nueva in "20600000021 Zeta" "20600000030 Ñandú" "20600000048 Árbol" "20600000056 Nube"; do
  crear empresas "{\"ruc\":\"${nueva%% *}\",\"razonSocial\":\"${nueva#* }\"}" >/dev/null
done
verificar "los nombres salen en orden alfabético, con tildes y Ñ" "Árbol Compañía Nube Ñandú Zeta" \
  "$(curl "${con_token[@]}" "$url/api/empresas" | campo '" ".join(e["razonSocial"].split()[0] for e in d)')"
ser "$de_luis"

kill "$api_pid"; wait "$api_pid" 2>/dev/null || true
if [ "${1:-}" = "--abierta" ]; then url=http://localhost:5080; encender Development "$url"; else encender Production "$url"; fi
abierto() { curl "${con_token[@]}" "$url/api/reportes" | campo 'd["reportes"][0]["estado"]' | grep -q Abierto; }
esperar 30 "la apertura automática" abierto
verificar "al arrancar, el sistema abre solo el mes que terminó" "Sistema" \
  "$(curl "${con_token[@]}" "$url/api/reportes/$(curl "${con_token[@]}" "$url/api/reportes" | campo 'd["reportes"][0]["id"]')/historial" | campo 'd[0]["quien"]')"

if [ "${1:-}" = "--abierta" ]; then
  cat <<FIN

Abierta en $url/scalar
  administrador: admin@infmen.test   $clave
  supervisor:    luis@infmen.test    clave-inicial-larga
  titular:       ana@infmen.test     clave-inicial-larga
  otro médico:   beto@infmen.test    clave-inicial-larga
El mes pasado está abierto y sin llenar; octubre de 2026 tiene una entrega devuelta.
Ctrl+C para cerrar y borrar todo.
FIN
  wait "$api_pid"
fi

[ $fallos -eq 0 ] && echo "Todo bien con PostgreSQL." || { echo "$fallos fallos."; exit 1; }
