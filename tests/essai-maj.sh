#!/bin/bash
# Mise a jour de bout en bout sur ce PC : dossier publie en $1, travail en $2, partie en $3 (installer ou envoyer). N'utilise ni Internet ni la barre de l'utilisateur.
A=$1; T=$2; PART=$3; C=bin-createur/LiquidWindowsCreateur.exe; W() { cygpath -w "$1"; }; ok() { echo "$([ "$2" = "$3" ] && echo "ok   " || echo "ECHEC") $1 ($2)"; }
export LIQUID_CREATOR=$(W $T/coffre) LIQUID_UPDATES=$(W $T/telecharge) LIQUID_SETTINGS=$(W $T/reglages.json) LIQUID_INSTANCE=-essai
rm -rf $T; mkdir -p $T/v1 $T/v2 $T/gh $T/casse $T/web
[ $PART = installer ] && { python tests/faux_github.py 18231 $T/web & P1=$!; } || { python tests/faux_github.py 18232 $T/gh & P2=$!; python tests/faux_github.py 18233 $T/gh panne & P3=$!; }; trap "kill $P1 $P2 $P3 2>/dev/null" EXIT
if [ $PART = installer ]; then
$C --pack "$(W $A)" "$(W $T/v1)" 1.1.0 http://127.0.0.1:18231 | cat; $C --pack "$(W $A)" "$(W $T/web)" 1.1.1 http://127.0.0.1:18231 | cat
mkdir $T/i; python -m zipfile -e $T/v1/LiquidWindows-1.1.0.zip $T/i; [ -f $T/i/canal.json ] || { echo "ECHEC extraction"; exit 1; }; echo garde > $T/i/perso.txt; ver() { python -c "import json,sys;print(json.load(open(sys.argv[1],encoding='utf-8-sig'))['Version'])" "$(W $T/i/canal.json)"; }
cp $T/web/version.json $T/bon.json
echo '{"AutoUpdate":true,"Widget":"aucun","Player":false,"Pinned":[]}' > $T/reglages.json
# 1. Annonce falsifiee : refusee.
sed -i 's/"Notes":"Essai"/"Notes":"Pirate"/' $T/web/version.json; $T/i/LiquidWindows.exe --keep-taskbar --seconds 7 > $T/1.txt 2>&1; ok "annonce falsifiee refusee" "$(ver) $(grep -c signature $T/1.txt)" "1.1.0 1"
# 2. Fichier modifie : refuse.
cp $T/bon.json $T/web/version.json; cp $T/web/*.zip $T/casse/; echo x >> $T/web/LiquidWindows-1.1.1.zip; $T/i/LiquidWindows.exe --keep-taskbar --seconds 9 > $T/2.txt 2>&1; ok "fichier modifie refuse" "$(ver) $(grep -c incorrect $T/2.txt)" "1.1.0 1"
# 3. Vraie mise a jour, installee toute seule une fois la barre cachee.
cp $T/casse/*.zip $T/web/; $T/i/LiquidWindows.exe --keep-taskbar --seconds 60 > $T/3.txt 2>&1; for i in $(seq 40); do [ "$(ver)" = 1.1.1 ] && break; sleep 1; done; sleep 5; ok "installee toute seule" "$(ver)" 1.1.1
RUN=$(powershell -NoProfile -Command "@(Get-Process LiquidWindows -ErrorAction SilentlyContinue | Where-Object Path -eq '$(W $T/i/LiquidWindows.exe)').Id"); ok "relancee" "$([ -n "$RUN" ] && echo oui)" oui; ok "restes effaces, fichier perso garde" "$(ls -d $T/i/.ancienne $T/i/.nouvelle 2>/dev/null | wc -l) $(cat $T/i/perso.txt)" "0 garde"
[ -n "$RUN" ] && powershell -NoProfile -Command "Stop-Process -Id $RUN"
else
# 4. Envoi vers le faux GitHub, puis envoi interrompu.
$C --send "$(W $A)" "$(W $T/gh)" 1.1.0 http://127.0.0.1:18232 | tail -1; ok "publiee" "$(curl -s 127.0.0.1:18232/etat | python -c "import json,sys;d=json.load(sys.stdin);print(d['live'][0]['tag'],[f[0] for f in d['live'][0]['files']],d['draft'])")" "v1.1.0 ['LiquidWindows-1.1.0.zip', 'version.json'] {}"
$C --send "$(W $A)" "$(W $T/casse)" 1.1.0 http://127.0.0.1:18232 | tail -1; $C --send "$(W $A)" "$(W $T/casse)" 1.1.2 http://127.0.0.1:18233 | tail -1; ok "envoi rate : rien en ligne" "$(curl -s 127.0.0.1:18233/etat)" '{"live": [], "draft": {}}'
fi
