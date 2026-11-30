# Relit les DXF électriques avec ezdxf et vérifie que chaque appareil du modèle a son bloc, avec les bons attributs.
# Usage : python3 tools/elec/verifier_dxf.py <dossier>   (le dossier contient les .dxf et, pour chacun, le .json attendu
# écrit par core.tests : liste des appareils { "bloc": ..., "attributs": { TAG: valeur } }).
import json, re, sys, pathlib
import ezdxf

def decode(s):  # \U+00E9 → é (encodage R12 de l'écrivain commun)
    return re.sub(r"\\U\+([0-9A-Fa-f]{4})", lambda m: chr(int(m.group(1), 16)), s)

erreurs = 0
dossier = pathlib.Path(sys.argv[1])
fichiers = sorted(dossier.glob("*.dxf"))
for f in fichiers:
    doc = ezdxf.readfile(f)
    attendu = json.loads(f.with_suffix(".json").read_text(encoding="utf-8"))
    lus = []
    for ins in doc.modelspace().query("INSERT"):
        lus.append((ins.dxf.name, {a.dxf.tag: decode(a.dxf.text) for a in ins.attribs}))
    for a in attendu:
        if not any(n == a["bloc"] and all(att.get(k) == v for k, v in a["attributs"].items()) for n, att in lus):
            print(f"{f.name} : bloc {a['bloc']} {a['attributs'].get('REPERE', '')} absent ou attributs faux"); erreurs += 1
    for n in {n for n, _ in lus}:
        if n not in doc.blocks: print(f"{f.name} : bloc {n} non défini"); erreurs += 1
    print(f"{f.name} : {len(attendu)} appareils, {len(lus)} insertions")
print("OK" if erreurs == 0 and fichiers else f"{erreurs} erreur(s)")
sys.exit(1 if erreurs or not fichiers else 0)
