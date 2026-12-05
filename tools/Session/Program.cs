using System.Text;
using Virex.Session;

Console.OutputEncoding = new UTF8Encoding(false);
var args_ = args.ToList();
string? Valeur(string nom) { var k = args_.IndexOf(nom); return k >= 0 && k + 1 < args_.Count ? args_[k + 1] : null; }
bool Drapeau(string nom) => args_.Contains(nom);
var depot = Valeur("--depot") ?? Environment.CurrentDirectory;
var etat = Valeur("--etat");

switch (args_.FirstOrDefault())
{
    case "start":
    {
        var r = Start.Executer(new OptionsStart(depot)
        {
            DossierEtat = etat, Court = Drapeau("--court"), Ouverture = Drapeau("--ouverture"), Verifier = !Drapeau("--sans-verif"),
            DelaiReseau = TimeSpan.FromSeconds(Drapeau("--ouverture") ? 15 : 60), Actualiser = Drapeau("--actualiser"), AvecGh = !Drapeau("--sans-gh"),
        });
        Console.WriteLine(r.Texte);
        // Le hook SessionStart ne doit jamais bloquer une séance : --court rend toujours 0
        return Drapeau("--court") || Drapeau("--ouverture") ? 0 : r.Code;
    }
    case "tache":
    {
        var sujet = args_.Count > 1 && !args_[1].StartsWith("--") ? args_[1] : null;
        var r = Tache.Executer(new OptionsTache(depot, sujet)
        {
            DossierEtat = etat, Prendre = Drapeau("--prendre"), Auteur = Valeur("--auteur"), Branche = Valeur("--branche"), Distinct = Valeur("--distinct"),
            Rendre = int.TryParse(Valeur("--rendre"), out var n) ? n : null,
        });
        Console.WriteLine(r.Texte);
        return r.Code;
    }
    case "verifier":
    {
        if (Drapeau("--fond")) { Console.SetOut(TextWriter.Null); Console.SetError(TextWriter.Null); }
        var (code, message) = Verification.Executer(new OptionsVerification(depot) { DossierEtat = etat, Reference = Valeur("--reference") ?? "origin/main", Refaire = Drapeau("--refaire") });
        Console.WriteLine(message);
        return code;
    }
    case "doctor":
    {
        var r = Doctor.Executer(new OptionsDoctor(depot) { DossierEtat = etat, LeverVerrou = Drapeau("--lever-verrou"), SansIa = Drapeau("--sans-ia") });
        Console.WriteLine(r.Texte);
        return r.Problemes == 0 ? 0 : 2;
    }
    case "finish":
    {
        var r = Finish.Executer(new OptionsFinish(depot)
        {
            DossierEtat = etat, Base = Valeur("--base"), Controler = Drapeau("--controler"), Noter = Valeur("--noter"),
            Auteur = Valeur("--auteur"), Publier = Drapeau("--publier"),
        });
        Console.WriteLine(r.Texte);
        return r.Code;
    }
    default:
        Console.WriteLine("""
            Virex · séances (collab/PROTOCOLE.md)
              start                 constater le dépôt, relever GitHub (sans --prune), comparer, lister les PR ; ne modifie aucune branche
              start --court         lecture locale seulement : ni réseau, ni verrou, ni écriture (utilisé par le hook de Claude Code)
              start --ouverture     à l'ouverture d'une séance : relevé court, qui travaille sur quoi, contrôle du dernier état intégré
              tache "<sujet>"       avant toute tâche : chercher si la fonction existe, est prise ou attend dans une PR
              tache "<sujet>" --prendre --auteur <prénom> [--distinct "…"]   réserver le sujet (issue [prise] sur GitHub)
              tache --rendre <numéro> --auteur <prénom>                      rendre sa prise
              verifier [--refaire]  tests du cœur sur le dernier état intégré, dans une copie hors du dépôt
              start --actualiser    en plus : avance rapide de main si c'est la branche courante, propre, en retard, et le relevé réussi
              doctor                outils, remote, verrous, empreintes de l'IA
              doctor --lever-verrou lever un verrou dont le processus est mort
              doctor --sans-ia      sans calculer les empreintes de l'IA (plus rapide)
              finish                constater le diff par zone (hors périmètre, non suivis), lister les contrôles selon l'impact
              finish --controler    en plus : lancer les contrôles faisables sur ce poste (tests du cœur, de l'outil)
              finish --noter "…"    en plus : écrire la séance dans collab/<auteur>/CONVERSATIONS.md et collab/TABLEAU.md (commit ciblé)
              finish --publier --base <branche>   en plus : pousser la branche (jamais forcé) et créer ou réutiliser la PR brouillon
            Options : --depot <dossier> (défaut : dossier courant), --etat <dossier> (défaut : dossier d'application), --sans-gh, --auteur thomas|enzo|ethan
            Codes : 0 fait · 1 pas un dépôt · 2 diagnostic avec des points à faire · 3 verrou occupé ou orphelin · 4 publication refusée ou en attente · 5 contrôle en échec · 6 notes non commitées · 7 sujet déjà pris · 8 travail proche à examiner
            """);
        return args_.Count == 0 || Drapeau("--help") || Drapeau("-h") ? 0 : 1;
}
