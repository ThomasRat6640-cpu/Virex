# Génère core/catalogue/<marque>.json. Une référence n'est écrite que si son code figure dans le document cité
# (texte d'une fiche PDF déjà extraite dans docs/, ou page web relue ici). Les autres sont listées comme REFUSÉES.
$racine = 'C:\Users\ethan\AppData\Local\Temp\claude\7aa437d9c0fd1780\664ed13d-e70e-4d15-8391-2940970e6fbe\scratchpad'
$docs = "$racine\docs"; $sortie = 'C:\Users\ethan\Documents\CalculLibre\core\catalogue'
$urls = @{}; Get-Content "$docs\_sources.tsv" -Encoding UTF8 | ForEach-Object { $p = $_ -split "`t"; $urls[$p[0]] = $p[1] }
$TH = 'https://www.thermador.fr/fr/'
$v24 = 'Servomoteur 3 points alimenté en 24 V (2 sorties relais, par un transformateur 24 V)'
$v010 = 'Position de la vanne par signal 0-10 V (sortie analogique), moteur alimenté en 24 V'
$actif = 'Mesure de température par signal 0-10 V (entrée analogique), transmetteur alimenté en 24 V'
$raz = 'Moteur 230 V tout ou rien avec retour à zéro (1 sortie relais)'
$bus = 'Température et réglages de la pièce, par le bus de la régulation'
# marque | préfixe | référence | type | désignation | source (clé de docs/ ou adresse) | câble | bornes | fonction
$lignes = @"
Thermador|th|SME130|vanne3V|Servomoteur 230 V, 3 points|${TH}sme130-servomoteur-electrique-230-v.html|||
Thermador|th|MVDB2303P|vanne3V|Moteur 230 V, 3 points, pour vanne de régulation|${TH}moteur-230-v-a-3-points-pour-vanne-de-regulation.html|||
Thermador|th|MVDB230RAZ|vanne3V|Moteur 230 V avec retour à zéro, pour vanne de régulation|${TH}moteur-230-v-avec-retour-a-zero-pour-vanne-de-regulation.html|3G1,5 mm²|relais|$raz
Thermador|th|SM24S|vanne3V|Servomoteur 24 V, 3 points|${TH}servomoteur-24v-pour-vanne-motorisee-3-points.html|3 × 0,75 mm²|relais2tbt|$v24
Thermador|th|SM24010S|vanne3V|Servomoteur 24 V, 5 Nm, 0-10 V|${TH}servomoteur-24v-5nm-ouverture-90degres-en-120-s-pour-vanne-melangeuse.html|3 × 0,75 mm²|analog|$v010
Thermador|th|MVDB24PROP|vanne3V|Moteur 24 V proportionnel 0-10 V|${TH}moteur-24-v-proportionnel-0-10v.html|3 × 0,75 mm²|analog|$v010
Thermador|th|EVA34013026A|pompe|EVOSTA 3 40/130, 1"|${TH}evosta-3-circulateurs-electroniques-a-raccords-union-domestique.html|||
Thermador|th|EVA340180A|pompe|EVOSTA 3 40/180, 1"1/2|${TH}evosta-3-circulateurs-electroniques-a-raccords-union-domestique.html|||
Thermador|th|EVA36013026A|pompe|EVOSTA 3 60/130, 1"|${TH}evosta-3-circulateurs-electroniques-a-raccords-union-domestique.html|||
Thermador|th|EVA360130A|pompe|EVOSTA 3 60/130, 1"1/2|${TH}evosta-3-circulateurs-electroniques-a-raccords-union-domestique.html|||
Thermador|th|EVA360180A|pompe|EVOSTA 3 60/180, 1"1/2|${TH}evosta-3-circulateurs-electroniques-a-raccords-union-domestique.html|||
Thermador|th|EVA360180XA|pompe|EVOSTA 3 60/180X, 2"|${TH}evosta-3-circulateurs-electroniques-a-raccords-union-domestique.html|||
Thermador|th|EVA38013026A|pompe|EVOSTA 3 80/130, 1"|${TH}evosta-3-circulateurs-electroniques-a-raccords-union-domestique.html|||
Thermador|th|EVA380130A|pompe|EVOSTA 3 80/130, 1"1/2|${TH}evosta-3-circulateurs-electroniques-a-raccords-union-domestique.html|||
Thermador|th|EVA380180A|pompe|EVOSTA 3 80/180, 1"1/2|${TH}evosta-3-circulateurs-electroniques-a-raccords-union-domestique.html|||
Thermador|th|EVA380180XA|pompe|EVOSTA 3 80/180X, 2"|${TH}evosta-3-circulateurs-electroniques-a-raccords-union-domestique.html|||
Thermador|th|AARM|aquastat|Aquastat d'applique à réarmement manuel|${TH}aquastat-d-applique-a-ressort-avec-rearmement-manuel-aquanorm.html|||
Thermador|th|AAR|aquastat|Aquastat de contrôle, réglage externe|${TH}aquastat-de-controle-avec-reglage-externe.html|||
Thermador|th|AARC|aquastat|Aquastat de contrôle, réglage sous le capot|${TH}aquastat-de-controle-avec-reglage-sous-le-capot.html|||
Thermador|th|TH542286|aquastat|Aquastat de sécurité|${TH}aquastat-de-securite.html|||
Thermador|th|TH540359|aquastat|Aquastat avec butée de réglage de 0 à 90 °C|${TH}aquastat-avec-butee-de-reglage-de-0-a-90degresc.html|||
Thermador|th|FLUS|flowSwitch|Flussostat chauffage et eau chaude sanitaire|${TH}flussostat-pour-chauffage-et-eau-chaude-sanitaire.html|||
Thermador|th|FLUSD|flowSwitch|Flussostat chauffage seul|${TH}flussostat-modele-chauffage-seul.html|||
Thermador|th|TA2|thermostat|Thermostat simple mécanique|${TH}thermostat-simple-mecanique.html|||
Thermador|th|TA2EH|thermostat|Thermostat simple mécanique été-hiver|${TH}thermostat-simple-mecanique-ete-hiver.html|||
Thermador|th|TAE2|thermostat|Thermostat étanche à sonde extérieure|${TH}thermostat-etanche-a-sonde-exterieure.html|||
Thermador|th|TAC32|thermostat|Thermostat étanche à sonde déportée 6 × 119 mm|${TH}thermostat-etanche-a-sonde-deportee-6x119-mm.html|||
Thermador|th|TAC33|thermostat|Thermostat étanche à sonde déportée 6 × 140 mm|${TH}thermostat-etanche-a-sonde-deportee-6x140-mm.html|||
Thermador|th|ZSEA30|sondeExt|Sonde extérieure pour AUTOMIX 30|${TH}sonde-exterieure-t2-pour-automix-30.html|||
Thermador|th|ZSDA30|sonde|Sonde de départ pour AUTOMIX 30|${TH}sonde-de-depart-t1-pour-automix-30.html|||
Thermador|th|ZSRA130|sonde|Sonde de départ pour régulation RA130|${TH}sonde-de-depart-pour-regulation-ra130.html|||
Thermador|th|ZSARA40|sondeAmb|Sonde d'ambiance, premier circuit|${TH}sonde-d-ambiance-pour-premier-circuit.html|||
Thermador|th|ZSA2RA40|sondeAmb|Sonde d'ambiance, deuxième circuit|${TH}sonde-d-ambiance-pour-deuxieme-circuit.html|||
Siemens|si|QAC22|sondeExt|Sonde de température extérieure LG-Ni1000|siemens-habitat|||
Siemens|si|QAD22|sonde|Sonde de température d'applique LG-Ni1000|siemens-habitat|||
Siemens|si|QAP21.2|sonde|Sonde de température chemisée LG-Ni1000|siemens-habitat|||
Siemens|si|QAP21.3|sonde|Sonde de température chemisée LG-Ni1000, pour eau chaude sanitaire|siemens-habitat|||
Siemens|si|QAA24|sondeAmb|Sonde de température ambiante LG-Ni1000|siemens-habitat|||
Siemens|si|QAA32|sondeAmb|Sonde de température ambiante CTN 3 kΩ|siemens-habitat|||
Siemens|si|QAA2012|sondeAmb|Sonde de température ambiante Pt1000|siemens-qaa|||
Siemens|si|QAA2030|sondeAmb|Sonde de température ambiante NTC 10 kΩ|siemens-qaa|||
Siemens|si|QAA2110|sondeAmb|Sonde de température ambiante Pt1000, classe B|siemens-qaa|||
Siemens|si|QAA2120|sondeAmb|Sonde de température ambiante LG-Ni1000|siemens-qaa|||
Siemens|si|RAA11|thermostat|Thermostat d'ambiance, consigne interne 8 à 30 °C|siemens-habitat|||
Siemens|si|RAA21|thermostat|Thermostat d'ambiance, consigne en façade 8 à 30 °C|siemens-habitat|||
Siemens|si|RDH100|thermostat|Thermostat d'ambiance filaire, à piles|siemens-habitat|||
Siemens|si|RDJ100|thermostat|Thermostat d'ambiance programmable filaire, à piles|siemens-habitat|||
Siemens|si|RAK-TB.1400S-M|aquastat|Thermostat de sécurité|siemens-habitat|||
Siemens|si|SAS31.00|vanne3V|Servomoteur de vanne 230 V, 3 points|siemens-habitat|||
Siemens|si|GDB341.9E|vanne3V|Servomoteur rotatif pour vanne mélangeuse, 230 V, 3 points|siemens-habitat|||
Siemens|si|SSB31|vanne3V|Servomoteur de petite vanne 230 V, 3 points|siemens-ssb|||
Siemens|si|SSB81|vanne3V|Servomoteur de petite vanne 24 V, 3 points|siemens-ssb|3 × 0,75 mm²|relais2tbt|$v24
Siemens|si|SSB61|vanne3V|Servomoteur de petite vanne 24 V, 0-10 V|siemens-ssb|3 × 0,75 mm²|analog|$v010
Sauter|sa|EGT301F102|sondeExt|Sonde de température extérieure Ni1000|sauter-1078923|||
Sauter|sa|EGT401F102|sondeExt|Sonde de température extérieure Pt1000|sauter-1078923|||
Sauter|sa|EGT601F102|sondeExt|Sonde de température extérieure Ni1000 TK5000|sauter-1078923|||
Sauter|sa|EGT301F031|sondeExt|Transmetteur de température extérieure 0-10 V|sauter-1078923|3 × 0,75 mm²||$actif
Sauter|sa|EGT311F102|sonde|Sonde de température d'applique Ni1000|sauter-1078925|||
Sauter|sa|EGT311F103|sonde|Sonde de température d'applique passive Ni1000|sauter-1178608|||
Sauter|sa|EGT411F102|sonde|Sonde de température d'applique Pt1000|sauter-1078925|||
Sauter|sa|EGT611F102|sonde|Sonde de température d'applique Ni1000 TK5000|sauter-1078925|||
Sauter|sa|EGT311F031|sonde|Transmetteur de température d'applique 0-10 V|sauter-1078925|3 × 0,75 mm²||$actif
Sauter|sa|EGT330F102|sondeAmb|Sonde de température ambiante Ni1000, en saillie|sauter-890796|||
Sauter|sa|EGT430F102|sondeAmb|Sonde de température ambiante Pt1000, en saillie|sauter-890796|||
Sauter|sa|EGT386F101|sondeAmb|Sonde de température ambiante encastrée Ni1000|sauter-911031|||
Sauter|sa|EGT486F101|sondeAmb|Sonde de température ambiante encastrée Pt1000|sauter-911031|||
Sauter|sa|EGT686F101|sondeAmb|Sonde de température ambiante encastrée NTC 10 kΩ|sauter-911031|||
Sauter|sa|AVM105F100|vanne3V|Servomoteur de vanne 230 V, 250 N, course en 30 s|sauter-avm-1013810|||
Sauter|sa|AVM105F120|vanne3V|Servomoteur de vanne 230 V, 250 N, course en 120 s|sauter-avm-1013810|||
Sauter|sa|AVM115F122|vanne3V|Servomoteur de vanne 24 V, 500 N|sauter-avm-1013810|3 × 0,75 mm²|relais2tbt|$v24
Sauter|sa|AVM115F901|vanne3V|Servomoteur de vanne 230 V, 500 N, pour vannes Valveco|sauter-avm-1013810|||
Sauter|sa|AVM105SF132|vanne3V|Servomoteur de vanne 24 V, 250 N, 0-10 V|sauter-avm-1013804|3 × 0,75 mm²|analog|$v010
Sauter|sa|AVM115SF132|vanne3V|Servomoteur de vanne 24 V, 500 N, 0-10 V|sauter-avm-1013804|3 × 0,75 mm²|analog|$v010
De Dietrich|dd|FM46|sondeExt|Sonde extérieure (colis)|dedietrich-richardson|||
De Dietrich|dd|AD212|sonde|Sonde pour eau chaude sanitaire, 5 m (colis)|dedietrich-richardson|||
De Dietrich|dd|AD199|sonde|Sonde départ après vanne, 2,5 m (colis)|dedietrich-richardson|||
De Dietrich|dd|AD250|sonde|Sonde système 5 m, ballon tampon ou départ cascade (colis)|dedietrich-richardson|||
De Dietrich|dd|FM52|sondeAmb|Commande à distance simplifiée avec sonde d'ambiance (colis)|dedietrich-richardson||bus|$bus
Grundfos|gr|99411165|pompe|ALPHA2 25-40 180|grundfos-afdb|||
Grundfos|gr|99411175|pompe|ALPHA2 25-60 180|grundfos-afdb|||
Grundfos|gr|99411424|pompe|ALPHA2 25-60 N 180|grundfos-99411424|||
Grundfos|gr|95047561|pompe|ALPHA2 L 25-40|grundfos-alpha2l|||
Grundfos|gr|95047566|pompe|ALPHA2 L 32-60|grundfos-alpha2l|||
Grundfos|gr|97924244|pompe|MAGNA3 25-40 180|grundfos-97924256|||
Grundfos|gr|97924245|pompe|MAGNA3 25-60 180|grundfos-97924256|||
Grundfos|gr|97924246|pompe|MAGNA3 25-80 180|grundfos-97924256|||
Grundfos|gr|97924247|pompe|MAGNA3 25-100 180|grundfos-97924256|||
Grundfos|gr|97924248|pompe|MAGNA3 25-120 180|grundfos-97924256|||
Grundfos|gr|97924254|pompe|MAGNA3 32-40 180|grundfos-97924256|||
Grundfos|gr|97924255|pompe|MAGNA3 32-60 180|grundfos-97924256|||
Grundfos|gr|97924256|pompe|MAGNA3 32-80 180|grundfos-97924256|||
Grundfos|gr|97924257|pompe|MAGNA3 32-100 180|grundfos-97924256|||
Grundfos|gr|97924258|pompe|MAGNA3 32-100 F 220|grundfos-97924256|||
Grundfos|gr|97924266|pompe|MAGNA3 40-40 F 220|grundfos-97924256|||
Grundfos|gr|97924267|pompe|MAGNA3 40-60 F 220|grundfos-97924256|||
Wilo|wi|Yonos PICO 15/1-4|pompe|Circulateur à haut rendement Yonos PICO 15/1-4|wilo-guide-anjou|||
Wilo|wi|Yonos PICO 15/1-6|pompe|Circulateur à haut rendement Yonos PICO 15/1-6|wilo-guide-anjou|||
Wilo|wi|Yonos PICO 25/1-4|pompe|Circulateur à haut rendement Yonos PICO 25/1-4|wilo-guide-anjou|||
Wilo|wi|Yonos PICO 25/1-6|pompe|Circulateur à haut rendement Yonos PICO 25/1-6|wilo-guide-anjou|||
Wilo|wi|Yonos PICO 30/1-4|pompe|Circulateur à haut rendement Yonos PICO 30/1-4|wilo-guide-anjou|||
Wilo|wi|Yonos PICO 30/1-6|pompe|Circulateur à haut rendement Yonos PICO 30/1-6|wilo-guide-anjou|||
Wilo|wi|Stratos PICO 25/1-4|pompe|Circulateur à haut rendement Stratos PICO 25/1-4|wilo-guide-anjou|||
Wilo|wi|Stratos PICO 25/1-6|pompe|Circulateur à haut rendement Stratos PICO 25/1-6|wilo-guide-anjou|||
Wilo|wi|Stratos PICO 30/1-4|pompe|Circulateur à haut rendement Stratos PICO 30/1-4|wilo-guide-anjou|||
Wilo|wi|Stratos PICO 30/1-6|pompe|Circulateur à haut rendement Stratos PICO 30/1-6|wilo-guide-anjou|||
Wilo|wi|4178162|pompe|Poly Yonos PICO 25/1-6|wilo-ds006870|||
Distech Controls|di|TS-I|sonde|Série TS-I : sonde à immersion 10 kΩ NTC type 2, avec doigt de gant|distech-tsi|||
"@ -split "`r?`n" | Where-Object { $_.Trim() }
$pages = @{}
function Texte([string]$src) {
    if ($pages.ContainsKey($src)) { return $pages[$src] }
    $t = ''
    if ($src -like 'http*') { try { $t = [string](Invoke-WebRequest -UseBasicParsing -TimeoutSec 30 -Uri $src -UserAgent 'Mozilla/5.0 (Windows NT 10.0; Win64; x64)').Content } catch { $t = '' } }
    elseif (Test-Path "$docs\$src.txt") { $t = [IO.File]::ReadAllText("$docs\$src.txt", [Text.Encoding]::UTF8) }
    $pages[$src] = $t; return $t
}
$parMarque = [ordered]@{}; $refus = @()
foreach ($l in $lignes) {
    $c = $l -split '\|'
    $marque, $prefixe, $ref, $type, $designation, $src, $cable, $bornes, $fonction = $c[0], $c[1], $c[2], $c[3], $c[4], $c[5], $c[6], $c[7], $c[8]
    $t = Texte $src
    $present = $t.Length -gt 0 -and ($t.Contains($ref) -or ($t -replace '\s', '').Contains(($ref -replace '\s', '')))
    if (-not $present) { $refus += "$marque $ref ($src)"; continue }
    $o = [ordered]@{ id = "$prefixe." + ($ref -replace '[^A-Za-z0-9.\-]', ''); type = $type; reference = $ref; designation = $designation }
    if ($cable) { $o.cable = $cable }; if ($bornes) { $o.bornes = $bornes }; if ($fonction) { $o.fonction = $fonction }
    $o.source = if ($src -like 'http*') { $src } else { $urls[$src] }
    if (-not $parMarque.Contains($marque)) { $parMarque[$marque] = @() }
    $parMarque[$marque] += , $o
}
Get-ChildItem $sortie -Filter *.json | Remove-Item -Confirm:$false
foreach ($m in $parMarque.Keys) {
    $nom = ($m.ToLowerInvariant() -replace ' ', '-') + '.json'
    $json = [ordered]@{ marque = $m; references = $parMarque[$m] } | ConvertTo-Json -Depth 5
    $json = [regex]::Replace($json, '\\u([0-9a-fA-F]{4})', { param($x) [string][char][Convert]::ToInt32($x.Groups[1].Value, 16) })
    [IO.File]::WriteAllText((Join-Path $sortie $nom), $json + "`n", (New-Object Text.UTF8Encoding $false))
    "{0,-18} {1,3} références" -f $m, $parMarque[$m].Count
}
"TOTAL : " + ($parMarque.Values | ForEach-Object { $_.Count } | Measure-Object -Sum).Sum
"REFUSÉES ($($refus.Count)) : " + ($refus -join ' ; ')
