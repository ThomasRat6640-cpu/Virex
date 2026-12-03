// `Virex.exe --essai-donnees <dossier>` : rejoue la récupération des données (anomalie V-01) dans des dossiers d'essai.
// Équivalent du --essai-donnees de l'app Mac. Ne touche jamais au profil réel : le vrai donnees.json est seulement LU.
// Résultat dans <dossier>\essai-donnees.txt ; code de sortie 1 au moindre échec. Code sans interface (compilable hors Windows).
using System.Text.Json;
using System.Text.Json.Nodes;
using Virex.Core.Magasin;

namespace Virex.Windows;

static class EssaiDonnees
{
    public static string? Demande()
    {
        var args = Environment.GetCommandLineArgs();
        int k = Array.IndexOf(args, "--essai-donnees");
        return k >= 0 && k + 1 < args.Length ? args[k + 1] : null;
    }

    public static int Lancer(string dossierDemande)
    {
        var reel = Store.Fichier;   // chemin du profil réel, avant de changer de dossier (aucune lecture des données ici)
        // Jamais de suppression : un sous-dossier neuf est créé dans le dossier demandé (un mauvais chemin ne peut rien effacer)
        var racine = Path.Combine(dossierDemande, $"essai-donnees-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}");
        Directory.CreateDirectory(racine);
        var journal = new List<string>();
        int echecs = 0;
        void Verifier(bool ok, string texte) { journal.Add($"  {(ok ? "ok    " : "ÉCHEC ")} {texte}"); if (!ok) echecs++; }
        byte[]? Octets(string f) { try { return File.ReadAllBytes(f); } catch { return null; } }
        bool Pareil(byte[]? a, byte[]? b) => a != null && b != null && a.AsSpan().SequenceEqual(b);
        var temoin = "COPIE-VALIDEE-TEMOIN"u8.ToArray();
        string Dossier(string nom) { var d = Path.Combine(racine, nom); Directory.CreateDirectory(d); return d; }

        // A. Un élément abîmé dans Projects, Cartouches et CatalogueChaufferie
        journal.Add("A · éléments illisibles dans trois listes");
        {
            var dir = Dossier("a-recuperation"); var f = Path.Combine(dir, "donnees.json");
            Store.ChargerDepuis(dir);
            var saine = new Project { Name = "Affaire saine" };
            saine.Calcs.Add(new SavedCalc { CalculatorId = "chauf.vase-expansion", Indice = "A" });
            saine.Calcs.Add(new SavedCalc { CalculatorId = "chauf.vase-expansion", Indice = "B" });
            Store.D.Projects.AddRange([saine, new Project { Name = "Affaire abîmée" }]);
            Store.D.Cartouches.AddRange([new Cartouche { Nom = "Cartouche sain" }, new Cartouche { Nom = "Cartouche abîmé" }]);
            Store.D.CatalogueChaufferie.AddRange([new RefChaufferie { Marque = "Saine" }, new RefChaufferie { Marque = "Abîmée" }]);
            Store.Save();
            var j = JsonNode.Parse(File.ReadAllText(f))!.AsObject();
            j["Projects"]![1]!["Calcs"] = "pas une liste";             // mauvais type : l'affaire entière est illisible
            j["Cartouches"]![1]!["Cases"] = 12;
            j["CatalogueChaufferie"]![1]!["Marque"] = new JsonArray();
            j["Futur"] = new JsonObject { ["Option"] = true };           // champ d'une version plus récente
            var original = System.Text.Encoding.UTF8.GetBytes(j.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            File.WriteAllBytes(f, original); File.WriteAllBytes(Path.Combine(dir, "donnees-copie.json"), temoin);

            Store.ChargerDepuis(dir);
            Verifier(Store.D.Projects.Select(p => p.Name).SequenceEqual(["Affaire saine"]) && Store.D.Projects.FirstOrDefault()?.Calcs.Count == 2, "l'affaire saine et ses 2 variantes sont ouvertes");
            Verifier(Store.D.Cartouches.Select(c => c.Nom).SequenceEqual(["Cartouche sain"]) && Store.D.CatalogueChaufferie.Select(r => r.Marque).SequenceEqual(["Saine"]), "les autres éléments sains sont ouverts");
            Verifier(Store.Rejets.Count == 3 && Store.Rejets.All(r => r.Position == 1), "3 éléments illisibles isolés (collection, position 1)");
            Verifier(Store.EnRecuperation && Store.EcritureBloquee && Store.Alerte != null, "récupération en attente, alerte visible");
            Store.TouchRecent("chauf.vase-expansion");
            Verifier(Pareil(Octets(f), original) && Store.ModificationsNonEnregistrees, "aucune écriture avant validation ; modifications signalées");
            for (int n = 1; n <= 2; n++) { Store.ChargerDepuis(dir); Verifier(Store.D.Projects.Count == 1 && Store.Rejets.Count == 3 && Pareil(Octets(f), original), $"redémarrage {n} : tout est encore là, fichier intact"); }
            Verifier(Store.EnregistrerRecuperation(), "récupération enregistrée sur action explicite");
            var copies = Directory.GetFiles(dir, "donnees-avant-recuperation-*.json");
            Verifier(copies.Length == 1 && Pareil(Octets(copies[0]), original), "original archivé à l'octet près");
            Verifier(Directory.GetFiles(dir, "donnees-rejets-*.json").Length == 1, "éléments illisibles archivés à part");
            Store.ChargerDepuis(dir);
            Verifier(!Store.EnRecuperation && Store.Rejets.Count == 0 && Store.D.Projects.FirstOrDefault()?.Calcs.Count == 2, "redémarrage après validation : données récupérées, aucun nouveau blocage");
            Verifier(JsonNode.Parse(File.ReadAllText(f))?["Futur"]?["Option"]?.GetValue<bool>() == true, "le champ inconnu a survécu à l'enregistrement");
            Verifier(Pareil(Octets(Path.Combine(dir, "donnees-copie.json")), temoin) == false, "copie validée actualisée seulement par une lecture complète (après validation)");
        }

        // B. Ancien format
        journal.Add("B · ancien format");
        {
            var dir = Dossier("b-ancien"); var f = Path.Combine(dir, "donnees.json");
            var ancien = "{\"Projects\":[{\"Id\":\"x\",\"Name\":\"Ancienne affaire\"}]}"u8.ToArray();
            File.WriteAllBytes(f, ancien);
            Store.ChargerDepuis(dir);
            Verifier(Store.D.Projects.Select(p => p.Name).SequenceEqual(["Ancienne affaire"]) && Store.Alerte == null && !Store.EcritureBloquee, "ancien fichier lu sans rejet ni alerte");
            Verifier(Pareil(Octets(Path.Combine(dir, "donnees-copie.json")), ancien), "copie validée écrite après une lecture complète");
        }

        // C. Enregistrement refusé par le système : alerte, fichier intact
        journal.Add("C · enregistrement refusé");
        {
            var dir = Dossier("c-refus"); var f = Path.Combine(dir, "donnees.json");
            Store.ChargerDepuis(dir); Store.D.Projects.Add(new Project { Name = "Affaire" }); Store.Save();
            var avant = Octets(f);
            Directory.CreateDirectory(f + ".tmp");   // le fichier temporaire ne peut plus être créé : refus réel, sur tous les systèmes
            Store.ChargerDepuis(dir); Store.TouchRecent("x");
            Verifier(Store.Alerte != null && Store.Alerte.Contains("pas pu être enregistrées"), "l'échec d'enregistrement est affiché");
            Verifier(Pareil(Octets(f), avant), "fichier intact");
            Directory.Delete(f + ".tmp");
            Store.TouchRecent("y");
            Verifier(Store.Alerte == null, "l'alerte disparaît quand l'enregistrement réussit de nouveau");
        }

        // D et F. JSON invalide, et fichier sans liste d'affaires : laissés intacts, écritures bloquées
        foreach (var (nom, contenu) in new[] { ("d-illisible", "{ pas du JSON"), ("f-vide", "{}") })
        {
            journal.Add($"{nom[..1].ToUpper()} · fichier « {contenu} »");
            var dir = Dossier(nom); var f = Path.Combine(dir, "donnees.json");
            var octets = System.Text.Encoding.UTF8.GetBytes(contenu);
            File.WriteAllBytes(f, octets); File.WriteAllBytes(Path.Combine(dir, "donnees-copie.json"), temoin);
            Store.ChargerDepuis(dir);
            Verifier(Store.EcritureBloquee && Store.Alerte != null, "écritures bloquées, alerte visible");
            Store.D.Projects.Add(new Project { Name = "Nouvelle" }); Store.Save();
            Verifier(Pareil(Octets(f), octets) && Pareil(Octets(Path.Combine(dir, "donnees-copie.json")), temoin), "fichier et dernière copie validée intacts");
            Verifier(!Store.EnregistrerRecuperation(), "pas de « récupération » sur un fichier qui n'est pas lisible");
        }

        // H. Valeurs nulles là où le magasin exige une valeur : rejetées, pas de copie validée remplacée
        journal.Add("H · valeurs nulles interdites");
        {
            var dir = Dossier("h-nulls"); var f = Path.Combine(dir, "donnees.json");
            var octets = "{\"Projects\":[null],\"Profile\":null}"u8.ToArray();
            File.WriteAllBytes(f, octets); File.WriteAllBytes(Path.Combine(dir, "donnees-copie.json"), temoin);
            Store.ChargerDepuis(dir);
            Verifier(Store.EnRecuperation && Store.Rejets.Count == 2 && Store.D.Profile != null && Store.D.Projects.Count == 0, "élément nul et profil nul rejetés, profil par défaut gardé");
            Verifier(Pareil(Octets(f), octets) && Pareil(Octets(Path.Combine(dir, "donnees-copie.json")), temoin), "fichier et dernière copie validée intacts");
        }

        // I. Valeur de calcul nulle dans un dictionnaire (Values) : l'affaire est illisible, pas un plantage à l'ouverture
        journal.Add("I · valeur de calcul nulle");
        {
            var dir = Dossier("i-valeur-nulle"); var f = Path.Combine(dir, "donnees.json");
            Store.ChargerDepuis(dir);
            var a = new Project { Name = "Avec valeur nulle" }; a.Calcs.Add(new SavedCalc { CalculatorId = "chauf.vase-expansion" });
            var b = new Project { Name = "Saine" };
            Store.D.Projects.AddRange([a, b]); Store.Save();
            var j = JsonNode.Parse(File.ReadAllText(f))!.AsObject();
            j["Projects"]![0]!["Calcs"]![0]!["Values"] = new JsonObject { ["debit"] = null };
            var octets = System.Text.Encoding.UTF8.GetBytes(j.ToJsonString()); File.WriteAllBytes(f, octets);
            Store.ChargerDepuis(dir);
            Verifier(Store.EnRecuperation && Store.D.Projects.Select(p => p.Name).SequenceEqual(["Saine"])
                     && Store.Rejets.Count == 1 && Store.Rejets[0].Erreur.Contains("Values[debit]"), "affaire avec une valeur nulle isolée, l'autre ouverte");
            Verifier(Pareil(Octets(f), octets), "fichier intact avant validation");
        }

        // G. Archive faite mais remplacement refusé : le blocage reste, nouvel essai sans seconde archive
        journal.Add("G · récupération en échec puis reprise");
        {
            var dir = Dossier("g-reprise"); var f = Path.Combine(dir, "donnees.json");
            Store.ChargerDepuis(dir); Store.D.Projects.AddRange([new Project { Name = "Saine" }, new Project { Name = "Abîmée" }]); Store.Save();
            var j = JsonNode.Parse(File.ReadAllText(f))!.AsObject(); j["Projects"]![1]!["Calcs"] = 3;
            var original = System.Text.Encoding.UTF8.GetBytes(j.ToJsonString()); File.WriteAllBytes(f, original);
            Store.ChargerDepuis(dir);
            Directory.CreateDirectory(f + ".tmp");
            Verifier(!Store.EnregistrerRecuperation() && Store.EnRecuperation && Store.EcritureBloquee, "remplacement refusé : la récupération reste à valider");
            Verifier(Pareil(Octets(f), original), "original intact");
            Directory.Delete(f + ".tmp");
            Verifier(Store.EnregistrerRecuperation(), "nouvel essai réussi");
            Verifier(Directory.GetFiles(dir, "donnees-avant-recuperation-*.json").Length == 1, "une seule archive de l'original");
        }

        // J. V-20 : corbeille des projets (homonymes, variantes, redémarrages, une écriture par opération)
        journal.Add("J · corbeille des projets (V-20)");
        {
            var dir = Dossier("j-corbeille"); var f = Path.Combine(dir, "donnees.json");
            Store.ChargerDepuis(dir);
            var a = new Project { Name = "Chaufferie" }; var b = new Project { Name = "Chaufferie" };
            foreach (var ind in new[] { "A", "B", "C" }) a.Calcs.Add(new SavedCalc { CalculatorId = "chauf.vase-expansion", Indice = ind });
            b.Calcs.Add(new SavedCalc { CalculatorId = "elec.section-cable" });
            Store.D.Projects.AddRange([a, b]); Store.Save();
            string Json(object o) => JsonSerializer.Serialize(o);
            var avantA = Json(a); var avantB = Json(b);
            int n0 = Store.EcrituresTentees;
            Store.MettreALaCorbeille(a.Id);
            Verifier(Store.EcrituresTentees == n0 + 1, "mise à la corbeille : une seule écriture");
            Verifier(Store.D.Projects.Select(p => p.Id).SequenceEqual([b.Id]) && Store.D.Corbeille.Select(r => r.Projet.Id).SequenceEqual([a.Id]), "le projet retiré va dans la corbeille, l'homonyme reste");
            Store.ChargerDepuis(dir);
            Verifier(Store.D.Corbeille.Count == 1 && Json(Store.D.Corbeille[0].Projet) == avantA && Json(Store.Project(b.Id)!) == avantB, "après redémarrage : projet entier dans la corbeille, l'autre intact");
            Verifier(Store.ResumeSuppression(a.Id)?.Contains("« Chaufferie » et ses 3 calculs") == true, "la confirmation donne le nom et le nombre de pièces");
            Store.ChargerDepuis(dir);
            Verifier(Store.D.Corbeille.Count == 1, "sans confirmation, rien n'est effacé");
            int n1 = Store.EcrituresTentees;
            Store.Restaurer(a.Id);
            Verifier(Store.EcrituresTentees == n1 + 1, "restauration : une seule écriture");
            Store.ChargerDepuis(dir);
            Verifier(Store.Project(a.Id) is { } ra && Json(ra) == avantA && Store.D.Corbeille.Count == 0, "après restauration et redémarrage : même identifiant, mêmes calculs");
            Directory.CreateDirectory(f + ".tmp");   // écriture refusée pendant la mise à la corbeille
            Store.MettreALaCorbeille(a.Id);
            Verifier(Store.Alerte != null, "écriture refusée : alerte visible");
            Directory.Delete(f + ".tmp");
            Store.ChargerDepuis(dir);
            Verifier(Store.D.Projects.Count(p => p.Id == a.Id) + Store.D.Corbeille.Count(r => r.Projet.Id == a.Id) == 1, "après redémarrage : le projet est à un seul endroit");
            Store.MettreALaCorbeille(b.Id); Store.SupprimerDefinitivement(b.Id);
            Store.ChargerDepuis(dir);
            Verifier(Store.Project(b.Id) == null && Store.D.Corbeille.Count == 0 && Store.Project(a.Id) != null, "suppression définitive seulement depuis la corbeille, l'autre projet intact");
        }

        // K. V-24 : projet proposé à l'enregistrement d'un calcul
        journal.Add("K · projet proposé à l'enregistrement (V-24)");
        {
            var dir = Dossier("k-destination");
            Store.ChargerDepuis(dir);
            Verifier(Store.IndexDestinationInitiale(null, Store.D.Projects) == 0, "aucun projet : « Nouveau projet » proposé");
            var a = new Project { Name = "Client A" }; var b = new Project { Name = "Client B" };
            Store.D.Projects.AddRange([a, b]); Store.Save();
            Verifier(Store.IndexDestinationInitiale(a, Store.D.Projects) == 0 && Store.IndexDestinationInitiale(b, Store.D.Projects) == 1, "calcul venant d'une affaire : cette affaire est proposée");
            Verifier(Store.IndexDestinationInitiale(null, Store.D.Projects) == -1, "depuis l'accueil : aucun projet proposé d'office");
            Verifier(Store.IndexDestinationInitiale(new Project { Name = "Disparu" }, Store.D.Projects) == -1, "affaire disparue : aucune proposition");
            Store.SaveCalc(new SavedCalc { CalculatorId = "chauf.vase-expansion" }, a.Id);
            Store.ChargerDepuis(dir);
            Verifier(Store.Project(a.Id)?.Calcs.Count == 1 && Store.Project(b.Id)?.Calcs.Count == 0, "après redémarrage : la pièce est dans A seulement");
        }

        // L. V-11 : plans rattachés à leur affaire, homonymes distingués, note, ancien plan, corbeille et restauration (données fictives)
        journal.Add("L · plans et affaires (V-11)");
        {
            var dir = Dossier("l-plans"); var f = Path.Combine(dir, "donnees.json");
            Store.ChargerDepuis(dir);
            var nord = new Project { Name = "Chaufferie", ClientCompany = "Client Nord (fictif)" };
            var sud = new Project { Name = "Chaufferie", ClientCompany = "Client Sud (fictif)" };
            Store.D.Projects.AddRange([nord, sud]); Store.Save();
            var planNord = new SavedSchema { Titre = "Plan chaufferie", Json = "{}" };
            var planSud = new SavedSchema { Titre = "Plan chaufferie", Json = "{}" };
            Store.SaveSchema(planNord, nord.Id); Store.SaveSchema(planSud, sud.Id);
            Store.ChargerDepuis(dir);
            Verifier(Store.Project(nord.Id)!.Schemas.Select(x => x.Id).SequenceEqual([planNord.Id]) && Store.Project(sud.Id)!.Schemas.Select(x => x.Id).SequenceEqual([planSud.Id]),
                     "après redémarrage : chaque plan dans son affaire");
            Verifier(Store.NomDistinct(Store.Project(nord.Id)!) != Store.NomDistinct(Store.Project(sud.Id)!) && Store.NomDistinct(Store.Project(nord.Id)!).Contains("Client Nord"),
                     "affaires homonymes distinguées dans les sélecteurs (client, date)");
            var jumelle = new Project { Name = "Chaufferie", ClientCompany = "Client Nord (fictif)", Created = Store.Project(nord.Id)!.Created };
            Store.D.Projects.Add(jumelle);
            Verifier(Store.NomDistinct(jumelle) != Store.NomDistinct(Store.Project(nord.Id)!) && Store.NomDistinct(jumelle).Contains("réf."), "affaires identiques en tout : distinguées par une référence");
            Store.D.Projects.Remove(jumelle); Store.Save();
            var (affaire, client) = Store.ContexteNote(Store.Project(sud.Id));
            Verifier(affaire == "Chaufferie" && client.Contains("Client Sud") && !client.Contains("Nord"), "la note d'un plan de l'affaire Sud reprend Sud et son client");
            Verifier(Store.ContexteNote(null) == ("", ""), "plan hors affaire (non enregistré) : note sans affaire");
            // Ancien plan, écrit sans les champs récents (Texte, Cartouche)
            var j = JsonNode.Parse(File.ReadAllText(f))!.AsObject();
            j["Projects"]![0]!["Schemas"]!.AsArray().Add(new JsonObject { ["Id"] = "ancien-plan", ["Titre"] = "Ancien plan", ["Json"] = "{}" });
            File.WriteAllText(f, j.ToJsonString());
            Store.ChargerDepuis(dir);
            Verifier(Store.Rejets.Count == 0 && Store.D.Projects.SelectMany(p => p.Schemas).Any(x => x.Id == "ancien-plan" && x.Cartouche == ""), "un ancien plan est lu sans rejet");
            Store.MettreALaCorbeille(nord.Id);
            Verifier(Store.D.Corbeille.Single().Projet.Schemas.Any(x => x.Id == planNord.Id), "affaire à la corbeille : ses plans la suivent, intacts");
            Store.ChargerDepuis(dir); Store.Restaurer(nord.Id); Store.ChargerDepuis(dir);
            Verifier(Store.Project(nord.Id)?.Schemas.Any(x => x.Id == planNord.Id) == true && Store.ContexteNote(Store.Project(nord.Id)).Client.Contains("Client Nord"),
                     "affaire restaurée : plan de nouveau rattaché, note avec la bonne affaire et le bon client");
        }

        // E. Profil réel : seulement lu, pour vérifier qu'il ne passerait pas en récupération
        journal.Add("E · fichier réel (lecture seule)");
        if (!OperatingSystem.IsWindows()) journal.Add("  info   profil réel lu seulement sous Windows (ailleurs, ce dossier peut être celui d'une autre app)");
        else if (File.Exists(reel))
        {
            var l = LectureTolerante.Lire<Donnees>(File.ReadAllText(reel), new JsonSerializerOptions { WriteIndented = true }, nameof(Donnees.Projects));
            if (l == null) Verifier(false, "le fichier réel n'est pas un fichier de données lisible");
            else
            {
                journal.Add($"  info   {l.Valeur.Projects.Count} affaire(s), {l.Valeur.Cartouches.Count} cartouche(s)");
                Verifier(l.Complete, l.Complete ? "aucun élément rejeté" : "éléments rejetés : " + string.Join(", ", l.Rejets.Select(r => $"{r.Collection}[{r.Position}]")));
            }
        }
        else journal.Add("  info   pas de fichier réel sur ce poste");

        journal.Add(echecs == 0 ? "Essai des données : tout est conforme." : $"Essai des données : {echecs} échec(s).");
        journal.Insert(0, $"Dossier de l'essai : {racine}");
        File.WriteAllLines(Path.Combine(racine, "essai-donnees.txt"), journal);
        foreach (var l in journal) Console.WriteLine(l);
        return echecs == 0 ? 0 : 1;
    }
}
