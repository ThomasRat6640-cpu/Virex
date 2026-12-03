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
            DossierEtat = etat, Court = Drapeau("--court"), Actualiser = Drapeau("--actualiser"), AvecGh = !Drapeau("--sans-gh"),
        });
        Console.WriteLine(r.Texte);
        // Le hook SessionStart ne doit jamais bloquer une séance : --court rend toujours 0
        return Drapeau("--court") ? 0 : r.Code;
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
              start --actualiser    en plus : avance rapide de main si c'est la branche courante, propre, en retard, et le relevé réussi
              doctor                outils, remote, verrous, empreintes de l'IA
              doctor --lever-verrou lever un verrou dont le processus est mort
              doctor --sans-ia      sans calculer les empreintes de l'IA (plus rapide)
              finish                constater le diff par zone (hors périmètre, non suivis), lister les contrôles selon l'impact
              finish --controler    en plus : lancer les contrôles faisables sur ce poste (tests du cœur, de l'outil)
              finish --noter "…"    en plus : écrire la séance dans collab/<auteur>/CONVERSATIONS.md et collab/TABLEAU.md (commit ciblé)
              finish --publier --base <branche>   en plus : pousser la branche (jamais forcé) et créer ou réutiliser la PR brouillon
            Options : --depot <dossier> (défaut : dossier courant), --etat <dossier> (défaut : dossier d'application), --sans-gh, --auteur thomas|enzo|ethan
            Codes : 0 fait · 1 pas un dépôt · 2 diagnostic avec des points à faire · 3 verrou occupé ou orphelin · 4 publication refusée ou en attente · 5 contrôle en échec
            """);
        return args_.Count == 0 || Drapeau("--help") || Drapeau("-h") ? 0 : 1;
}
