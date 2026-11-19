<p align="center"><img src="Resources/logo/virex-icon-1024.png" width="160" alt="Logo Virex"></p>

# Virex

**La première IA de dimensionnement énergétique et fluidique 100 % coupée d'internet, pour garantir la confidentialité de vos clients.**

*(anciennement CalculLibre ; les noms internes du code — dossiers, exécutable, bibliothèque `libCalculLibreCore` — restent inchangés.)*

Application macOS **gratuite** de calculs techniques du bâtiment, avec **notes de calcul PDF imprimables**.
Équivalent libre des calculateurs en ligne payants (CVC, plomberie, électricité, structure, enveloppe).

## Installer

```sh
./build_app.sh
```

L'app est construite en release puis installée dans `~/Applications/CalculLibre.app`.
Le dossier de compilation est placé hors iCloud (`~/Library/Developer/CalculLibre-build`),
car `codesign` refuse les attributs étendus posés par iCloud Drive.

Au premier lancement : **CalculLibre ▸ Réglages (⌘,)** pour saisir la raison sociale,
les coordonnées, le rédacteur et le logo. Ces informations forment l'en-tête de toutes les notes.

## Utiliser

1. Choisir un calculateur (liste par catégorie, ou recherche dans la barre latérale).
2. Renseigner le formulaire : les résultats, vérifications et formules se mettent à jour en direct.
3. **Note de calcul** pour l'aperçu PDF, **Imprimer** (⌘P) ou **Exporter PDF** (⌘E).
4. **Enregistrer** pour ranger le calcul dans un projet (affaire, client, chantier). Un calcul
   enregistré se rouvre avec ses valeurs, et se duplique en variante par clic droit.

Les données (projets et réglages) sont dans
`~/Library/Application Support/CalculLibre/donnees.json`.

## La note de calcul

PDF A4 prêt à joindre à un devis ou à un dossier technique :

- en-tête : logo, raison sociale, coordonnées, mention du logiciel ;
- cartouche : affaire, indice, rédacteur, date ;
- **1. Hypothèses** : toutes les données d'entrée, groupées comme dans le formulaire ;
- **2. Résultats et vérifications** : résultats clés, tableau « calculé / limite / statut »,
  conclusion de conformité, tableaux de comparaison ;
- **3. Justification** : chaque formule littérale, puis avec les valeurs substituées, puis le résultat ;
- **4. Références normatives et limites de validité**, observations du rédacteur ;
- avertissement de responsabilité et zone de signature.

Pagination automatique, en-tête courant et numéro de page sur les pages suivantes.

## Architecture

```
Sources/CalculLibre/
  Core/
    Model.swift      protocole Calculator, Field/Inputs (saisie), CalcResult
                     (KeyResult, Check, Step, ResultTable), formatage français
    Categories.swift catégories et pôles métier
    Catalog.swift    assemblage de tous les modules
    Store.swift      projets, calculs enregistrés, fiche entreprise (JSON)
    NotePDF.swift    moteur de rendu de la note A4 (CoreGraphics), paginé
    SelfTest.swift   mode --selftest
  UI/
    App.swift            fenêtre, barre latérale, projets, réglages
    CalculatorView.swift formulaire, résultats, aperçu, impression, export
  Modules/            un fichier par domaine, N calculateurs par fichier
```

Ajouter un calculateur : écrire une `struct` conforme à `Calculator` dans le fichier de son
domaine et l'ajouter au tableau `all` de l'`enum <Domaine>Modules`. Rien d'autre à brancher :
l'interface et la note PDF se construisent à partir de `fields` et de `CalcResult`.

## Contrôle intégré

```sh
swift build && .build/debug/CalculLibre --selftest /tmp/notes    # tous les modules
.build/debug/CalculLibre --selftest /tmp/notes elec              # un préfixe seulement
```

Calcule chaque module avec ses valeurs par défaut, affiche les résultats clés et le statut,
écrit une note PDF par module dans le dossier indiqué, et sort en erreur si un module échoue
ou si deux identifiants sont en doublon.

## Avertissement

Les résultats sont des aides au dimensionnement, sous la responsabilité de leur utilisateur.
Les méthodes simplifiées sont signalées comme telles dans les limites de validité de chaque
calculateur. Pour tout calcul réglementaire opposable (structure, sécurité incendie,
accessibilité), la validation par un bureau d'études ou un ingénieur habilité reste nécessaire.

Logiciel libre, sans abonnement, sans compte et sans envoi de données : tout est calculé
localement sur le Mac.
