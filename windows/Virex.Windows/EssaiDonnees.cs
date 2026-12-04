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

        // M. V-09 : le dossier compte toutes les pièces, même un calcul d'une ancienne version (données fictives)
        journal.Add("M · pièces du dossier d'affaire (V-09)");
        {
            var dir = Dossier("m-pieces");
            Store.ChargerDepuis(dir);
            var p = new Project { Name = "Chaufferie école (fictive)", ClientCompany = "Client d'essai" };
            p.Schemas.Add(new SavedSchema { Titre = "Plan chaufferie", Json = "{}" });
            var t0 = new DateTime(2026, 5, 28, 22, 0, 0);
            var a = new SavedCalc { CalculatorId = "chauf.vase-expansion", Title = "Vase indice A", Values = new() { ["v"] = new StoredValue { N = 120 } }, Indice = "A", Date = t0 };
            var b = new SavedCalc { CalculatorId = "chauf.vase-expansion", Title = "Vase indice B", Values = new() { ["v"] = new StoredValue { N = 300 } }, Indice = "B", Date = t0.AddMinutes(1) };
            var ancien = new SavedCalc { CalculatorId = "ancien.calcul-retire", Title = "Calcul d'une ancienne version", Values = new() { ["x"] = new StoredValue { N = 1 } }, Indice = "A", Date = t0.AddMinutes(2) };
            p.Calcs.AddRange([a, b, ancien]);
            for (int k = 1; k <= 45; k++)
                p.Calcs.Add(new SavedCalc { CalculatorId = "chauf.vase-expansion", Title = $"Série {k:00}", Values = new() { ["v"] = new StoredValue { N = 100 + k } }, Indice = "A", Date = t0.AddMinutes(3 + k) });
            Store.D.Projects.Add(p); Store.Save();
            Store.ChargerDepuis(dir);   // affaire fermée puis rouverte
            var rp = Store.Project(p.Id)!;
            var pieces = Virex.Windows.Dossier.Pieces(rp, Store.DossierDonnees, premier: rp.Schemas.Count + 1);
            Verifier(pieces.Count == 48 && pieces.Select(x => x.Numero).SequenceEqual(Enumerable.Range(2, 48)), $"{pieces.Count} pièce(s) sur 48, numérotées 2 à 49 après le schéma, sans trou");
            var retire = pieces.SingleOrDefault(x => x.Calcul.Id == ancien.Id);
            Verifier(retire?.Motif?.Contains("ancien.calcul-retire") == true && retire.StatutJoint.StartsWith("impossible"), "le calcul d'une ancienne version reste, avec son motif");
            Verifier(pieces.Select(x => x.Reference).Distinct().Count() == 48, "chaque pièce a sa référence");
            var pa = pieces.Single(x => x.Calcul.Id == a.Id); var pb = pieces.Single(x => x.Calcul.Id == b.Id);
            Verifier(pa.PrincipalJoint?.Value == "18" && pa.IndiceJoint == "A" && pb.PrincipalJoint?.Value == "35" && pb.IndiceJoint == "B",
                     $"indice A garde ses valeurs ({pa.PrincipalJoint?.Value}) après la création de B ({pb.PrincipalJoint?.Value})");
        }

        // N. V-09 : instantané à l'émission. Archive, réémission, nom pris, écarts, échec d'écriture, récupération, archive altérée
        journal.Add("N · émission des notes (V-09)");
        {
            var dir = Dossier("n-emission"); var f = Path.Combine(dir, "donnees.json");
            Store.ChargerDepuis(dir);
            var p = new Project { Name = "Chaufferie collège (fictive)" };
            var t0 = new DateTime(2026, 5, 28, 22, 0, 0);
            var a = new SavedCalc { CalculatorId = "chauf.vase-expansion", Title = "Vase indice A", Values = new() { ["v"] = new StoredValue { N = 120 } }, Indice = "A", Date = t0 };
            var b = new SavedCalc { CalculatorId = "chauf.vase-expansion", Title = "Vase indice B", Values = new() { ["v"] = new StoredValue { N = 300 } }, Indice = "B", Date = t0.AddMinutes(1) };
            p.Calcs.Add(a); Store.D.Projects.Add(p); Store.Save();
            // Le PDF lui-même est produit par NotePdf (WinUI) : ici, des octets témoins, archivés et vérifiés à l'octet près
            (Emission? E, string? Err) Emettre(SavedCalc c, string temoin, DateTime quand)
            {
                var r = Virex.Windows.Dossier.Calculer(c)!.Value.r;
                return Store.Emettre(System.Text.Encoding.UTF8.GetBytes(temoin), Virex.Windows.Dossier.Figer(r), Virex.Windows.Dossier.Statut(r), c.Title, c.Indice,
                                     c.Values.ToDictionary(kv => kv.Key, kv => kv.Value), c.Comment, c.Id, p.Id, quand);
            }
            var pdf1 = "%PDF témoin : note A, première émission";
            var e1 = Emettre(a, pdf1, t0.AddSeconds(10)).E;
            Verifier(e1 != null && Pareil(Octets(Path.Combine(dir, e1.Archive)), System.Text.Encoding.UTF8.GetBytes(pdf1)), $"1re émission de A : octets archivés ({e1?.Archive})");
            Store.SaveCalc(b, p.Id);
            var e2 = Emettre(a, "%PDF témoin : note A, réémission", t0.AddSeconds(20)).E;
            Verifier(e2 != null && e2.Archive != e1?.Archive && e2.Indice == "A", "A réémis au même indice : deuxième archive, sans écraser la première");
            // Nom déjà pris : un autre nom, l'existant intact
            var tPris = t0.AddSeconds(30);
            var pris = Path.Combine(dir, $"emissions/{p.Id[..8]}/{b.Id[..8]}-indB-{tPris:yyyyMMdd-HHmmss-fff}.pdf");
            File.WriteAllText(pris, "DÉJÀ-LÀ");
            var eB = Emettre(b, "%PDF témoin : note B", tPris).E;
            Verifier(eB?.Archive.EndsWith("-2.pdf") == true && File.ReadAllText(pris) == "DÉJÀ-LÀ", "nom d'archive déjà pris : nouveau nom (-2), l'existant intact");
            // Réenregistrer comme l'écran (objet neuf, sans historique) garde les émissions
            Store.SaveCalc(new SavedCalc { Id = b.Id, CalculatorId = b.CalculatorId, Title = b.Title, Values = b.Values, Indice = b.Indice, Date = b.Date }, p.Id);
            Verifier(Store.Project(p.Id)!.Calcs.Single(x => x.Id == b.Id).Emissions?.Count == 1, "réenregistrer un calcul sans historique garde ses émissions");
            // Redémarrage
            Store.ChargerDepuis(dir);
            var hist = Store.Project(p.Id)!.Calcs.Single(x => x.Id == a.Id).Emissions ?? [];
            Verifier(hist.Count == 2 && hist.All(e => Virex.Windows.Dossier.ArchiveIntacte(e, Store.DossierDonnees) != null), "après redémarrage : deux émissions de A, empreintes justes");
            Verifier(Pareil(Octets(Path.Combine(dir, hist[0].Archive)), System.Text.Encoding.UTF8.GetBytes(pdf1)), "le premier PDF de A est intact, octet pour octet");
            // Calcul modifié après l'émission : le dossier joint la note émise et dit l'écart
            var a2 = new SavedCalc { Id = a.Id, CalculatorId = a.CalculatorId, Title = a.Title, Values = new() { ["v"] = new StoredValue { N = 200 } }, Indice = "A", Date = a.Date };
            Store.SaveCalc(a2, p.Id);
            Store.ChargerDepuis(dir);
            var pieces = Virex.Windows.Dossier.Pieces(Store.Project(p.Id)!, Store.DossierDonnees);
            var pa = pieces.Single(x => x.Calcul.Id == a.Id); var pb = pieces.Single(x => x.Calcul.Id == b.Id);
            Verifier(pa.Archive != null && Store.Empreinte(pa.Archive) == hist[1].Empreinte, "le dossier joint la dernière note émise de A");
            Verifier(pa.PrincipalJoint?.Value == "18" && pa.Principal?.value == "25" && pa.EtatEmission?.Texte.Contains("diffère de l'émission du") == true
                     && pa.EtatEmission?.Texte.Contains("aujourd'hui : 25 L") == true && pa.EtatEmission?.Alerte == true,
                     $"bordereau : valeur émise ({pa.PrincipalJoint?.Value}), écart signalé ({pa.EtatEmission?.Texte})");
            Verifier(pb.EtatEmission is { Alerte: false } eb && eb.Texte.StartsWith("émise le"), "B inchangé : émise, sans écart");
            // Écarts sans effet sur les résultats : observations, saisie, objet
            string Ligne(Action<SavedCalc> changer)
            {
                var c = Store.Copie(b); c.Emissions = null; changer(c); Store.SaveCalc(c, p.Id);
                return Virex.Windows.Dossier.Pieces(Store.Project(p.Id)!, Store.DossierDonnees).Single(x => x.Calcul.Id == b.Id).EtatEmission?.Texte ?? "";
            }
            var lObs = Ligne(c => c.Comment = "Observation ajoutée après l'émission");
            Verifier(lObs.Contains("observations") && !lObs.Contains("résultats"), "observations changées, résultats identiques : écart signalé");
            var lSai = Ligne(c => c.Values["champ-sans-effet"] = new StoredValue { N = 1 });
            Verifier(lSai.Contains("saisies") && !lSai.Contains("résultats"), "saisie sans effet sur les résultats : écart signalé");
            var lObj = Ligne(c => c.Title = "Vase B renommé");
            Verifier(lObj.Contains("objet") && !lObj.Contains("saisies"), "objet changé : écart signalé");
            var lDef = Ligne(c => { var calc = Virex.Core.Catalog.calculator(c.CalculatorId)!; foreach (var fd in calc.fields) c.Values.TryAdd(fd.id, StoredValue.From(fd.defaultValue)); });
            Verifier(!lDef.Contains("diffère"), "saisies complétées par les valeurs par défaut : pas un écart");
            Ligne(_ => { });
            // Échec d'écriture des données : aucune émission, archive retirée, alerte
            var dossierArchives = Path.Combine(dir, "emissions", p.Id[..8]);
            int avant = Directory.GetFiles(dossierArchives).Length;
            File.Move(f, Path.Combine(dir, "donnees-de-cote.json"));
            Directory.CreateDirectory(Path.Combine(f, "bloque"));   // donnees.json devient un dossier : l'écriture échoue
            var e3 = Emettre(b, "%PDF témoin : note B, échec", t0.AddSeconds(40));
            Verifier(e3.E == null && Store.Project(p.Id)!.Calcs.Single(x => x.Id == b.Id).Emissions?.Count == 1 && Directory.GetFiles(dossierArchives).Length == avant && Store.Alerte != null,
                     "écriture des données en échec : aucune émission, archive retirée, alerte");
            Directory.Delete(Path.Combine(f, "bloque")); Directory.Delete(f);   // deux dossiers vides créés par l'essai (jamais de suppression récursive)
            File.Move(Path.Combine(dir, "donnees-de-cote.json"), f);
            Store.ChargerDepuis(dir);
            Verifier(Store.Project(p.Id)!.Calcs.Single(x => x.Id == b.Id).Emissions?.Count == 1, "après redémarrage : toujours une seule émission de B");
            // Données en récupération : émission refusée
            var j = JsonNode.Parse(File.ReadAllText(f))!.AsObject();
            j["Cartouches"] = new JsonArray(new JsonObject { ["Cases"] = 12 });
            File.WriteAllText(f, j.ToJsonString());
            Store.ChargerDepuis(dir);
            Verifier(Store.EnRecuperation && Emettre(b, "%PDF témoin : refus", t0.AddSeconds(50)).E == null, "données en récupération : émission refusée");
            // Archive altérée : rien d'altéré n'est joint, le bordereau le dit
            File.WriteAllText(Path.Combine(dir, hist[1].Archive), "altéré");
            var pAlt = Virex.Windows.Dossier.Pieces(Store.Project(p.Id)!, Store.DossierDonnees).Single(x => x.Calcul.Id == a.Id);
            Verifier(pAlt.Archive == null && pAlt.EtatEmission?.Texte.Contains("archive introuvable ou altérée") == true, "archive altérée : non jointe, signalée");
        }

        // O. Corbeille des plans (issue 69) : un plan retiré n'est pas perdu ; restauré dans son projet (données fictives)
        journal.Add("O · corbeille des plans (issue 69)");
        {
            var dir = Dossier("o-corbeille-plans"); var f = Path.Combine(dir, "donnees.json");
            Store.ChargerDepuis(dir);
            var p = new Project { Name = "Chaufferie (fictive)" };
            var plan = new SavedSchema { Titre = "Plan chaufferie", Texte = "chaudière gaz 24 kW", Json = "{\"essai\":1}" };
            p.Schemas.AddRange([plan, new SavedSchema { Titre = "Autre plan", Json = "{}" }]);
            Store.D.Projects.Add(p); Store.Save();
            int avant = Store.EcrituresTentees;
            Store.MettrePlanALaCorbeille(p.Id, plan.Id);
            Verifier(Store.EcrituresTentees == avant + 1, "mise à la corbeille : une seule écriture");
            Store.ChargerDepuis(dir);
            Verifier(Store.Project(p.Id)!.Schemas.Select(x => x.Titre).SequenceEqual(["Autre plan"]) && Store.D.CorbeillePlans.Single().Plan.Id == plan.Id,
                     "après redémarrage : le plan est dans la corbeille, plus dans le projet");
            var r = Store.D.CorbeillePlans.Single();
            Verifier(r.ProjetId == p.Id && r.Plan.Texte == plan.Texte && r.Plan.Json == plan.Json, "dans la corbeille, le plan est entier, avec son projet");
            Verifier(Store.ResumeSuppressionPlan(plan.Id)?.Contains("Plan chaufferie") == true && Store.ResumeSuppressionPlan(plan.Id)?.Contains("Chaufferie (fictive)") == true,
                     "la confirmation donne le nom du plan et son projet");
            // Projet à la corbeille : restauration du plan refusée, rien ne change ; projet restauré : le plan revient
            Store.MettreALaCorbeille(p.Id);
            Verifier(Store.RestaurerPlan(plan.Id)?.Contains("restaurez d'abord le projet") == true && Store.D.CorbeillePlans.Count == 1, "projet à la corbeille : restauration refusée, le plan reste dans la corbeille");
            Store.Restaurer(p.Id);
            Verifier(Store.RestaurerPlan(plan.Id) == null, "projet restauré : le plan peut revenir");
            Store.ChargerDepuis(dir);
            Verifier(Store.Project(p.Id)!.Schemas.Any(x => x.Id == plan.Id && x.Json == plan.Json) && Store.D.CorbeillePlans.Count == 0, "après redémarrage : plan restauré dans son projet, corbeille vide");
            Store.MettrePlanALaCorbeille(p.Id, plan.Id); Store.SupprimerPlanDefinitivement(plan.Id);
            Store.ChargerDepuis(dir);
            Verifier(Store.D.CorbeillePlans.Count == 0 && Store.Project(p.Id)!.Schemas.Count == 1, "suppression définitive (après confirmation) : le plan seul est effacé");
            // Ancien fichier sans corbeille des plans : lu sans rejet
            var j = JsonNode.Parse(File.ReadAllText(f))!.AsObject();
            j.Remove("CorbeillePlans"); File.WriteAllText(f, j.ToJsonString());
            Store.ChargerDepuis(dir);
            Verifier(Store.Rejets.Count == 0 && Store.D.CorbeillePlans.Count == 0, "ancien fichier (sans corbeille des plans) : lu sans rejet");
        }

        // Q. Corbeille des calculs (issue 78) : restauré avec ses valeurs, ses indices A et B et les PDF d'origine ;
        //    les PDF émis ne sont jamais effacés (règle validée par Codex)
        journal.Add("Q · corbeille des calculs (issue 78)");
        {
            var dir = Dossier("q-corbeille-calculs"); var f = Path.Combine(dir, "donnees.json");
            Store.ChargerDepuis(dir);
            var autre = new Project { Name = "Autre projet (fictif)" };   // le calcul ne doit jamais y atterrir
            var p = new Project { Name = "Chaufferie lycée (fictive)" };
            var t0 = new DateTime(2026, 5, 30, 9, 0, 0);
            var c = new SavedCalc { CalculatorId = "chauf.vase-expansion", Title = "Vase chaufferie", Values = new() { ["v"] = new StoredValue { N = 150 } }, Indice = "A", Date = t0, Comment = "essai" };
            p.Calcs.Add(c); Store.D.Projects.AddRange([autre, p]); Store.Save();
            Emission? Emettre(string temoin, DateTime quand)
            {
                var x = Store.Project(p.Id)!.Calcs.First(k => k.Id == c.Id);
                var r = Virex.Windows.Dossier.Calculer(x)!.Value.r;
                return Store.Emettre(System.Text.Encoding.UTF8.GetBytes(temoin), Virex.Windows.Dossier.Figer(r), Virex.Windows.Dossier.Statut(r), x.Title, x.Indice,
                                     x.Values.ToDictionary(kv => kv.Key, kv => kv.Value), x.Comment, x.Id, p.Id, quand).Item1;
            }
            var eA = Emettre("%PDF témoin : vase, indice A", t0.AddSeconds(10));
            Store.SaveCalc(new SavedCalc { Id = c.Id, CalculatorId = c.CalculatorId, Title = c.Title, Values = new() { ["v"] = new StoredValue { N = 220 } }, Indice = "B", Date = t0, Comment = c.Comment }, p.Id);
            var eB = Emettre("%PDF témoin : vase, indice B", t0.AddSeconds(20));
            string Json(SavedCalc? x) => x == null ? "" : JsonSerializer.Serialize(x);
            var avant = Json(Store.Project(p.Id)!.Calcs.FirstOrDefault(k => k.Id == c.Id));
            var emis = new[] { eA, eB };
            var octets = emis.Select(e => e == null ? null : Octets(Path.Combine(dir, e.Archive))).ToArray();
            bool PdfIntacts() => emis.Zip(octets).All(z => z.First != null && z.Second != null && Pareil(Octets(Path.Combine(dir, z.First.Archive)), z.Second)
                                                         && Store.Empreinte(z.Second) == z.First.Empreinte);
            Verifier(eA != null && eB != null && Store.Project(p.Id)!.Calcs.First(k => k.Id == c.Id).Emissions?.Select(e => e.Indice).SequenceEqual(["A", "B"]) == true && PdfIntacts(),
                     "calcul fictif émis aux indices A puis B : deux PDF archivés");
            int n0 = Store.EcrituresTentees;
            Store.MettreCalculALaCorbeille(p.Id, c.Id);
            Verifier(Store.EcrituresTentees == n0 + 1, "mise à la corbeille : une seule écriture");
            Store.ChargerDepuis(dir);
            var rc = Store.D.CorbeilleCalculs.FirstOrDefault();
            Verifier(Store.Project(p.Id)?.Calcs.Count == 0 && Store.D.CorbeilleCalculs.Count == 1 && Json(rc?.Calcul) == avant && rc?.ProjetId == p.Id,
                     "après redémarrage : le calcul est entier dans la corbeille (valeurs, indice B, historique A et B), plus dans le projet");
            Verifier(PdfIntacts(), "à la corbeille : les deux PDF émis sont intacts");
            var resume = Store.ResumeSuppressionCalcul(c.Id) ?? "";
            Verifier(resume.Contains("Vase chaufferie") && resume.Contains("Chaufferie lycée") && resume.Contains("Les 2 notes émises (PDF) restent dans le dossier des émissions"),
                     "la confirmation donne le titre, le projet et dit que les 2 notes émises restent");
            Store.MettreALaCorbeille(p.Id);
            var refus = Store.RestaurerCalcul(c.Id);
            Verifier(refus?.Contains("restaurez d'abord le projet") == true && Store.D.CorbeilleCalculs.Count == 1 && Store.D.Corbeille.Count == 1 && autre.Calcs.Count == 0,
                     $"projet dans la corbeille : restauration refusée (« {refus} »), rien ne change");
            Store.Restaurer(p.Id);
            Verifier(Store.RestaurerCalcul(c.Id) == null, "projet restauré : le calcul se restaure");
            Store.ChargerDepuis(dir);
            var restaure = Store.Project(p.Id)?.Calcs.FirstOrDefault(k => k.Id == c.Id);
            Verifier(Json(restaure) == avant && Store.D.CorbeilleCalculs.Count == 0 && Store.D.Projects.All(x => x.Id == p.Id || x.Calcs.Count == 0),
                     "restauré : même identifiant, mêmes valeurs, indice B, historique A et B ; corbeille vide");
            var piece = Store.Project(p.Id) is { } pp ? Virex.Windows.Dossier.Pieces(pp, Store.DossierDonnees).FirstOrDefault() : null;
            Verifier(piece?.Archive != null && Pareil(piece.Archive, octets[1]!) && piece.EtatEmission?.Alerte == false && PdfIntacts(),
                     $"restauré : le dossier joint le PDF d'origine de l'indice B, sans écart (« {piece?.EtatEmission?.Texte} »)");
            Store.MettreALaCorbeille(p.Id);
            Verifier(Store.ResumeSuppression(p.Id)?.Contains("Les 2 notes émises (PDF) restent") == true, "confirmation de suppression du projet : les 2 notes émises restent");
            Store.Restaurer(p.Id);
            SavedCalc? Dans(string id) => Store.Project(p.Id)?.Calcs.FirstOrDefault(k => k.Id == id);
            var v = Store.Variante(Dans(c.Id) ?? c);
            Store.SaveCalc(v, p.Id);
            var pv = Store.Project(p.Id) is { } pq ? Virex.Windows.Dossier.Pieces(pq, Store.DossierDonnees).FirstOrDefault(x => x.Calcul.Id == v.Id) : null;
            Verifier(v.Id != c.Id && v.Emissions == null && Dans(v.Id) is { Emissions: null } && pv != null && pv.Archive == null && pv.EtatEmission == null
                     && Dans(c.Id)?.Emissions?.Count == 2,
                     "variante : nouvel identifiant, aucun historique d'émissions, aucune note de l'original jointe ; l'original garde le sien");
            // « Dupliquer le projet » : la copie n'a rien émis
            var cp = Store.CopieProjet(Store.Project(p.Id)!);
            var pcp = Virex.Windows.Dossier.Pieces(cp, Store.DossierDonnees);
            Verifier(cp.Id != p.Id && cp.Calcs.Count == 2 && cp.Calcs.All(x => x.Emissions == null && x.Id != c.Id && x.Id != v.Id) && pcp.All(x => x.Archive == null && x.EtatEmission == null)
                     && Dans(c.Id)?.Emissions?.Count == 2,
                     "projet dupliqué : calculs sans historique d'émissions, aucune note de l'original jointe ; l'original garde le sien");
            Store.MettreCalculALaCorbeille(p.Id, c.Id); Store.MettreCalculALaCorbeille(p.Id, v.Id); Store.SupprimerCalculDefinitivement(c.Id);
            Store.ChargerDepuis(dir);
            Verifier(Store.D.CorbeilleCalculs.Select(x => x.Calcul.Id).SequenceEqual([v.Id]) && Store.Project(p.Id)?.Calcs.Any(k => k.Id == c.Id) == false && PdfIntacts(),
                     "suppression définitive : ce calcul seul est effacé, les deux PDF émis restent intacts");
            Store.MettreALaCorbeille(p.Id); Store.SupprimerDefinitivement(p.Id);
            var refus2 = Store.RestaurerCalcul(v.Id);
            Verifier(refus2?.Contains("supprimé définitivement") == true && Store.D.CorbeilleCalculs.Count == 1 && Store.D.CorbeilleCalculs.Select(Store.ProjetDuCalculRetire).FirstOrDefault() == "projet supprimé"
                     && Store.D.Projects.All(x => x.Calcs.Count == 0),
                     "projet supprimé définitivement : le calcul reste dans la corbeille, restauration refusée");
            Store.SupprimerCalculDefinitivement(v.Id);
            Verifier(Store.D.CorbeilleCalculs.Count == 0 && PdfIntacts(), "puis supprimé définitivement ; les PDF émis toujours là");
            var j = JsonNode.Parse(File.ReadAllText(f))!.AsObject();
            j.Remove("CorbeilleCalculs"); File.WriteAllText(f, j.ToJsonString());
            Store.ChargerDepuis(dir);
            Verifier(Store.Rejets.Count == 0 && Store.D.CorbeilleCalculs.Count == 0 && Store.D.Projects.Select(x => x.Name).SequenceEqual(["Autre projet (fictif)"]),
                     "ancien fichier (sans corbeille des calculs) : lu sans rejet");
        }

        journal.Add("R · échange d'affaire avec Virex Mac (L03)");
        {
            var src = Dossier("r-echange-source");
            Store.ChargerDepuis(src);
            var t0 = new DateTime(2026, 6, 2, 8, 30, 0, 123);
            var p = new Project
            {
                Name = "Réseau de chaleur essai (fictif)", Kind = "commercial", Site = "Zone test", Client = "Client test", ClientCompany = "Société fictive",
                ContactName = "Contact fictif", ContactRole = "Chargé d'affaires", Created = t0,
                Lieu = new LieuMaison { Libelle = "1 rue de l'Essai, Ville fictive", Lon = 2.35, Lat = 48.85, Pays = "FR", Departement = "75" },
                Logo = "LOGO-PNG-TEMOIN"u8.ToArray(),
            };
            var c = new SavedCalc { CalculatorId = "chauf.vase-expansion", Title = "Vase réseau", Values = new() { ["v"] = new StoredValue { N = 300 } }, Indice = "A", Date = t0, Comment = "essai R" };
            var variante = new SavedCalc { CalculatorId = "chauf.vase-expansion", Title = "Vase réseau (variante)", Values = new() { ["v"] = new StoredValue { N = 450 } }, Indice = "A", Date = t0.AddMinutes(1) };
            p.Calcs.AddRange([c, variante]);
            // Plan dessiné par le cœur, avec texte, cartouche et date à la milliseconde : tout doit revenir tel quel d'un passage sur Mac
            var pidEssai = Virex.Core.Pid.toJson(Virex.Core.PidGen.SchemaGenerator.generer("chaudière gaz 24 kW, 2 radiateurs", "Nom interne du schéma (plan renommé sous Windows)").Item1).ToJsonString();
            p.Schemas.Add(new SavedSchema { Titre = "Plan essai", Texte = "chaudière gaz 24 kW, 2 radiateurs (texte Windows)", Json = pidEssai, Cartouche = "aucun", Date = t0.AddMinutes(2) });
            Store.D.Projects.Add(p); Store.Save();
            Emission? Emettre(string temoin, DateTime quand)
            {
                var x = Store.Project(p.Id)!.Calcs.First(k => k.Id == c.Id);
                var r = Virex.Windows.Dossier.Calculer(x)!.Value.r;
                return Store.Emettre(System.Text.Encoding.UTF8.GetBytes(temoin), Virex.Windows.Dossier.Figer(r), Virex.Windows.Dossier.Statut(r), x.Title, x.Indice,
                                     x.Values.ToDictionary(kv => kv.Key, kv => kv.Value), x.Comment, x.Id, p.Id, quand).Item1;
            }
            var eA = Emettre("%PDF témoin R : indice A", t0.AddSeconds(10));
            Store.SaveCalc(new SavedCalc { Id = c.Id, CalculatorId = c.CalculatorId, Title = c.Title, Values = new() { ["v"] = new StoredValue { N = 350 } }, Indice = "B", Date = t0, Comment = c.Comment }, p.Id);
            var eB = Emettre("%PDF témoin R : indice B", t0.AddSeconds(20));
            // Le calcul repasse à l'indice C sans être émis : le fichier doit garder « indice C non émis », B restant la dernière émission
            Store.SaveCalc(new SavedCalc { Id = c.Id, CalculatorId = c.CalculatorId, Title = c.Title, Values = new() { ["v"] = new StoredValue { N = 350 } }, Indice = "C", Date = t0, Comment = c.Comment }, p.Id);
            var (texte, errExport) = Store.ExporterAffaire(p.Id);
            Verifier(eA != null && eB != null && texte != null && errExport == null, $"export de l'affaire fictive (2 calculs, 2 notes émises, 1 plan) {(errExport ?? "")}");
            // Dates comparées comme instants (heure locale, au même moment) ; le chemin d'archive change forcément d'un poste à l'autre
            static DateTimeOffset I(DateTime d) => new(DateTime.SpecifyKind(d, d.Kind == DateTimeKind.Utc ? DateTimeKind.Utc : DateTimeKind.Local));
            string Fige(Project x) => JsonSerializer.Serialize(new
            {
                x.Id, x.Name, x.Kind, x.Site, x.Client, x.ClientCompany, x.ContactName, x.ContactRole, x.ContactPhone, x.ContactEmail, x.Property, Created = I(x.Created), x.Lieu, x.Logo,
                Calcs = x.Calcs.Select(k => new { k.Id, k.CalculatorId, k.Title, k.Values, k.Indice, Date = I(k.Date), k.Comment,
                    Emissions = k.Emissions?.Select(e => new { Date = I(e.Date), e.Indice, e.Objet, e.Resultats, e.Statut, e.Version, e.Empreinte, e.Saisies, e.Commentaire }) }),
                Schemas = x.Schemas.Select(s => new { s.Id, s.Titre, s.Texte, s.Json, s.Cartouche, Date = I(s.Date) }),
            });
            var avant = Fige(Store.Project(p.Id)!);
            var octetsSource = Virex.Windows.Dossier.Pieces(Store.Project(p.Id)!, Store.DossierDonnees).First(x => x.Calcul.Id == c.Id).Archive;

            var dst = Dossier("r-echange-destination"); var f = Path.Combine(dst, "donnees.json");
            int Pdfs() => Directory.Exists(Path.Combine(dst, "emissions")) ? Directory.EnumerateFiles(Path.Combine(dst, "emissions"), "*.pdf", SearchOption.AllDirectories).Count() : 0;
            Store.ChargerDepuis(dst); Store.D.Projects.Add(new Project { Name = "Affaire déjà là (fictive)" }); Store.Save();
            int n0 = Store.EcrituresTentees;
            var (importe, errImport) = Store.ImporterAffaire(texte ?? "");
            Verifier(importe != null && errImport == null && Store.EcrituresTentees == n0 + 1 && Pdfs() == 2, $"import : une seule écriture, 2 PDF réarchivés {(errImport ?? "")}");
            Store.ChargerDepuis(dst);
            var q = Store.Project(p.Id);
            Verifier(q != null && Fige(q) == avant, "après redémarrage : affaire identique (identifiants, valeurs, indices, dates, lieu, logo, émissions, plan au même JSON)");
            var pieces = q == null ? [] : Virex.Windows.Dossier.Pieces(q, Store.DossierDonnees);
            var pc = pieces.FirstOrDefault(x => x.Calcul.Id == c.Id); var pv = pieces.FirstOrDefault(x => x.Calcul.Id == variante.Id);
            Verifier(pc?.Archive != null && Pareil(pc.Archive, octetsSource) && pc.Emission?.Indice == "B" && pc.EtatEmission?.Texte.Contains("indice C non émis") == true,
                     $"calcul importé : joint le PDF émis B à l'octet près ; l'indice C reste non émis (« {pc?.EtatEmission?.Texte} »)");
            Verifier(pv != null && pv.Archive == null && pv.EtatEmission == null, "variante importée : aucune note émise, aucune note de l'original jointe");
            Verifier(Store.D.Projects.Count == 2 && Store.D.Projects.Any(x => x.Name == "Affaire déjà là (fictive)"), "l'affaire déjà présente est intacte");

            // Même affaire une deuxième fois : refus avant toute écriture, l'affaire existante est nommée
            var octetsF = Octets(f); n0 = Store.EcrituresTentees;
            var (_, refus) = Store.ImporterAffaire(texte ?? "");
            Verifier(refus?.Contains("déjà dans Virex") == true && refus.Contains("Réseau de chaleur essai") && Store.EcrituresTentees == n0 && Pareil(Octets(f), octetsF) && Pdfs() == 2,
                     $"même affaire réimportée : refusée sans rien écrire (« {refus} »)");
            var maj = JsonNode.Parse(texte ?? "{}")!.AsObject(); maj["projet"]!["id"] = p.Id.ToUpperInvariant();
            var (_, refusMaj) = Store.ImporterAffaire(maj.ToJsonString());
            Verifier(refusMaj?.Contains("déjà dans Virex") == true && Store.EcrituresTentees == n0 && Pareil(Octets(f), octetsF) && Pdfs() == 2,
                     "même affaire, identifiant écrit en majuscules (comme sur Mac) : refusée sans rien écrire");
            Store.MettreALaCorbeille(p.Id); octetsF = Octets(f); n0 = Store.EcrituresTentees;
            var (_, refusCorbeille) = Store.ImporterAffaire(texte ?? "");
            Verifier(refusCorbeille?.Contains("dans la corbeille") == true && Store.EcrituresTentees == n0 && Pareil(Octets(f), octetsF) && Pdfs() == 2,
                     $"affaire dans la corbeille : import refusé sans rien écrire (« {refusCorbeille} »)");
            Store.Restaurer(p.Id);

            // Fichier dont seul l'identifiant de l'affaire change : ses calculs existent déjà → refus
            var j = JsonNode.Parse(texte ?? "{}")!.AsObject(); j["projet"]!["id"] = Guid.NewGuid().ToString();
            octetsF = Octets(f); n0 = Store.EcrituresTentees;
            var (_, refusCalc) = Store.ImporterAffaire(j.ToJsonString());
            Verifier(refusCalc?.Contains("le calcul « Vase réseau »") == true && Store.EcrituresTentees == n0 && Pareil(Octets(f), octetsF) && Pdfs() == 2,
                     $"calcul déjà présent sous une autre affaire : refusé sans rien écrire (« {refusCalc} »)");

            // Identifiant existant écrit avec des accolades : refusé (forme non canonique), rien d'écrit
            var acc = JsonNode.Parse(texte ?? "{}")!.AsObject(); acc["projet"]!["id"] = "{" + p.Id + "}";
            var (_, refusAcc) = Store.ImporterAffaire(acc.ToJsonString());
            Verifier(refusAcc?.Contains("UUID attendu") == true && Store.EcrituresTentees == n0 && Pareil(Octets(f), octetsF) && Pdfs() == 2,
                     $"identifiant avec accolades : refusé sans rien écrire (« {refusAcc} »)");
            // Clé répétée (fichier ambigu) : refus clair, aucune exception
            var rep = (texte ?? "").Replace("\"version\": 1,", "\"version\": 1, \"version\": 2,");
            var (_, refusRep) = Store.ImporterAffaire(rep);
            Verifier(rep != texte && refusRep?.Contains("répétée") == true && Pareil(Octets(f), octetsF) && Pdfs() == 2, $"clé répétée : refusée sans rien écrire (« {refusRep} »)");
            // Ancien calcul dont l'identifiant n'est pas un UUID : l'export, relu par le cœur, est refusé avec son motif
            var ancien = new Project { Name = "Ancienne affaire (fictive)" }; ancien.Calcs.Add(new SavedCalc { Id = "calc-ancien", CalculatorId = "chauf.vase-expansion", Title = "Ancien calcul" });
            Store.D.Projects.Add(ancien);
            var (tAncien, errAncien) = Store.ExporterAffaire(ancien.Id);
            Store.D.Projects.Remove(ancien);
            Verifier(tAncien == null && errAncien?.Contains("export impossible") == true && errAncien.Contains("UUID attendu"), $"export relu par le cœur : refusé avec son motif (« {errAncien} »)");

            // Seul le plan existe déjà (affaire et calculs neufs) : refus aussi
            var jp = JsonNode.Parse(texte ?? "{}")!.AsObject(); jp["projet"]!["id"] = Guid.NewGuid().ToString();
            foreach (var x in jp["calculs"]!.AsArray()) x!["id"] = Guid.NewGuid().ToString();
            var (_, refusPlan) = Store.ImporterAffaire(jp.ToJsonString());
            Verifier(refusPlan?.Contains("le plan « Plan essai »") == true && Store.EcrituresTentees == n0 && Pareil(Octets(f), octetsF) && Pdfs() == 2,
                     $"plan déjà présent sous une autre affaire : refusé sans rien écrire (« {refusPlan} »)");

            // Fichiers refusés par le cœur : version future, PDF altéré
            var futur = JsonNode.Parse(texte ?? "{}")!.AsObject(); futur["version"] = 2;
            var (_, refusFutur) = Store.ImporterAffaire(futur.ToJsonString());
            var altere = JsonNode.Parse(texte ?? "{}")!.AsObject(); altere["projet"]!["id"] = Guid.NewGuid().ToString();
            altere["calculs"]![0]!["emissions"]![0]!["pdf"] = Convert.ToBase64String("%PDF modifié"u8.ToArray());
            var (_, refusAltere) = Store.ImporterAffaire(altere.ToJsonString());
            Verifier(refusFutur?.Contains("version plus récente") == true && refusAltere?.Contains("altéré") == true && Pareil(Octets(f), octetsF) && Pdfs() == 2,
                     $"version future et PDF altéré : refusés sans rien écrire (« {refusFutur} » ; « {refusAltere} »)");

            // Écriture refusée : rien ne reste (ni affaire, ni PDF)
            var neuf = Dossier("r-echange-ecriture-refusee");
            Store.ChargerDepuis(neuf); Store.D.Projects.Add(new Project { Name = "Témoin (fictif)" }); Store.Save();
            Directory.CreateDirectory(Path.Combine(neuf, "donnees.json.tmp"));
            var (pEchec, errEchec) = Store.ImporterAffaire(texte ?? "");
            int pdfsNeuf = Directory.Exists(Path.Combine(neuf, "emissions")) ? Directory.EnumerateFiles(Path.Combine(neuf, "emissions"), "*.pdf", SearchOption.AllDirectories).Count() : 0;
            Directory.Delete(Path.Combine(neuf, "donnees.json.tmp"));
            Store.ChargerDepuis(neuf);
            Verifier(pEchec == null && errEchec?.Contains("Rien n'est importé") == true && pdfsNeuf == 0 && Store.Project(p.Id) == null && Store.D.Projects.Count == 1,
                     $"écriture refusée : import annulé, aucun PDF laissé, affaire absente après redémarrage (« {errEchec} »)");

            // Archivage impossible pour la 2e note (son nom est pris par un dossier) : la 1re est retirée, rien n'est gardé
            var arch = Dossier("r-echange-archive-refusee");
            Store.ChargerDepuis(arch); Store.D.Projects.Add(new Project { Name = "Témoin (fictif)" }); Store.Save();
            var bloque = Path.Combine(arch, "emissions", p.Id[..8], $"{c.Id[..8]}-indB-{t0.AddSeconds(20):yyyyMMdd-HHmmss-fff}.pdf");
            Directory.CreateDirectory(bloque);
            var (pArch, errArch) = Store.ImporterAffaire(texte ?? "");
            int pdfsArch = Directory.EnumerateFiles(Path.Combine(arch, "emissions"), "*.pdf", SearchOption.AllDirectories).Count();
            Store.ChargerDepuis(arch);
            Verifier(pArch == null && errArch?.Contains("archive des notes émises impossible") == true && pdfsArch == 0 && Store.Project(p.Id) == null,
                     $"archivage refusé au milieu : la note déjà archivée est retirée, affaire absente (« {errArch} »)");

            // Données en récupération : import refusé, fichier intact
            var recup = Dossier("r-echange-recuperation"); var fr = Path.Combine(recup, "donnees.json");
            File.WriteAllText(fr, "{\"Projects\":[{\"Name\":\"Saine (fictive)\"},{\"Name\":3,\"Calcs\":12}]}");
            Store.ChargerDepuis(recup); var octetsR = Octets(fr);
            var (pRecup, errRecup) = Store.ImporterAffaire(texte ?? "");
            Verifier(Store.EnRecuperation && pRecup == null && errRecup?.Contains("récupération") == true && Pareil(Octets(fr), octetsR) && !Directory.Exists(Path.Combine(recup, "emissions")),
                     $"données en récupération : import refusé, rien d'écrit (« {errRecup} »)");

            // Réexport depuis la destination : même contenu que le fichier d'origine (hors date d'export)
            Store.ChargerDepuis(dst);
            var (texte2, _) = Store.ExporterAffaire(p.Id);
            string SansExport(string? t) { var o = JsonNode.Parse(t ?? "{}")!.AsObject(); o.Remove("exporteLe"); o.Remove("application"); return o.ToJsonString(); }
            Verifier(texte2 != null && SansExport(texte2) == SansExport(texte), "réexport après import : fichier identique à l'original (hors date d'export)");
            // Ancien résultat Mac sans « principal » : le champ reste absent après import et réexport (pas de « false » ajouté)
            var sansP = JsonNode.Parse(texte ?? "{}")!.AsObject();
            foreach (var cx in sansP["calculs"]!.AsArray()) foreach (var ex in cx!["emissions"]?.AsArray() ?? []) foreach (var rx in ex!["resultats"]?.AsArray() ?? []) rx!.AsObject().Remove("principal");
            Store.ChargerDepuis(Dossier("r-echange-principal-absent"));
            var (pSans, errSans) = Store.ImporterAffaire(sansP.ToJsonString());
            var (tSans, _) = pSans == null ? (null, null) : Store.ExporterAffaire(pSans.Id);
            Verifier(tSans != null && !tSans.Contains("\"principal\"") && SansExport(tSans) == SansExport(sansP.ToJsonString()),
                     $"résultat émis sans « principal » : absent après aller-retour {errSans}");
            Store.ChargerDepuis(dst);

            // Archive émise manquante : export refusé
            Store.ChargerDepuis(src);
            File.Delete(Path.Combine(src, eA!.Archive));
            var (tManque, errManque) = Store.ExporterAffaire(p.Id);
            Verifier(tManque == null && errManque?.Contains("introuvable ou altérée") == true, $"note émise introuvable : export refusé (« {errManque} »)");
            File.WriteAllText(Path.Combine(racine, "r-affaire-fictive" + Virex.Core.Echange.Extension), texte ?? "");

            // Aller-retour avec Virex Mac : le fichier exporté par le Mac (r-affaire-mac.virex-affaire.json de son essai) est importé ici,
            // puis réexporté dans retour-windows.virex-affaire.json, à rendre à l'essai Mac (VIREX_RETOUR_WINDOWS)
            if (Environment.GetEnvironmentVariable("VIREX_ALLER_RETOUR") is { Length: > 0 } cheminMac && File.Exists(cheminMac))
            {
                var aller = File.ReadAllText(cheminMac);
                var w = Dossier("r-echange-depuis-mac");
                Store.ChargerDepuis(w);
                var (pm, errMac) = Store.ImporterAffaire(aller);
                Store.ChargerDepuis(w);
                var pieceB = pm == null ? null : Store.Project(pm.Id) is { } qm ? Virex.Windows.Dossier.Pieces(qm, Store.DossierDonnees).FirstOrDefault(x => x.Emission != null) : null;
                Verifier(pm != null && pieceB?.Archive != null && pieceB.EtatEmission?.Texte.Contains("non émis") == true,
                         $"fichier du Mac importé : note émise jointe, indice courant non émis (« {pieceB?.EtatEmission?.Texte} ») {errMac}");
                var (retour, errRetour) = pm == null ? (null, "rien d'importé") : Store.ExporterAffaire(pm.Id);
                Verifier(retour != null && SansExport(retour) == SansExport(aller), $"réexport vers le Mac : identique au fichier du Mac (hors date et application) {errRetour}");
                File.WriteAllText(Path.Combine(racine, "retour-windows" + Virex.Core.Echange.Extension), retour ?? "");
            }
            else journal.Add("  info   aller-retour Mac : VIREX_ALLER_RETOUR non fourni");

            // Aller-retour Windows → Mac → Windows : VIREX_ALLER_WINDOWS (r-affaire-fictive d'un essai Windows) et VIREX_RETOUR_MAC (ce que le Mac rend)
            if (Environment.GetEnvironmentVariable("VIREX_ALLER_WINDOWS") is { Length: > 0 } ca && File.Exists(ca)
                && Environment.GetEnvironmentVariable("VIREX_RETOUR_MAC") is { Length: > 0 } cr && File.Exists(cr))
            {
                string allerW = File.ReadAllText(ca), retourM = File.ReadAllText(cr);
                var w = Dossier("r-echange-retour-mac");
                Store.ChargerDepuis(w);
                var (pr, errR) = Store.ImporterAffaire(retourM);
                Store.ChargerDepuis(w);
                var qr = pr == null ? null : Store.Project(pr.Id);
                var plr = qr?.Schemas.FirstOrDefault();
                var pjr = qr == null ? null : Virex.Windows.Dossier.Pieces(qr, Store.DossierDonnees).FirstOrDefault(x => x.Emission != null);
                Verifier(qr != null && plr is { Cartouche: "aucun" } && plr.Texte.Contains("texte Windows") && plr.Date.Millisecond == 123 && pjr?.Archive != null,
                         $"retour du Mac : plan avec son texte, son cartouche et sa date (ms), note émise jointe {errR}");
                Verifier(SansExport(retourM) == SansExport(allerW), "retour du Mac : fichier identique à l'aller Windows (hors date et application)");
            }
            else journal.Add("  info   aller-retour Windows → Mac : VIREX_ALLER_WINDOWS et VIREX_RETOUR_MAC non fournis");
        }

        // E. Profil réel : seulement lu, pour vérifier qu'il ne passerait pas en récupération
        // S. V-17 dans une affaire importée : une longueur négative garde la pièce, avec son motif, avec ou sans note émise jointe
        journal.Add("S · longueur négative dans une affaire importée (V-17)");
        {
            var src = Dossier("s-v17-source"); Store.ChargerDepuis(src);
            var p = new Project { Name = "Réseau essai V-17 (fictif)" };
            var c = new SavedCalc { CalculatorId = "plomb.perte-charge", Title = "Tronçon essai", Values = new() { ["longueur"] = new StoredValue { N = 25 } }, Indice = "A" };
            p.Calcs.Add(c); Store.D.Projects.Add(p); Store.Save();
            var r = Virex.Windows.Dossier.Calculer(c)!.Value.r;
            var (e, errE) = Store.Emettre("%PDF témoin : tronçon à 25 m"u8.ToArray(), Virex.Windows.Dossier.Figer(r), Virex.Windows.Dossier.Statut(r), c.Title, c.Indice,
                                          c.Values.ToDictionary(kv => kv.Key, kv => kv.Value), c.Comment, c.Id, p.Id);
            var (txt, errX) = Store.ExporterAffaire(p.Id);
            var dst17 = Dossier("s-v17-destination"); Store.ChargerDepuis(dst17);
            var (pi, errI) = Store.ImporterAffaire(txt ?? "");
            var ci = pi == null ? null : Store.Project(pi.Id)?.Calcs.FirstOrDefault();
            if (ci != null) { ci.Values["longueur"] = new StoredValue { N = -1 }; Store.Save(); }
            var avec = pi == null ? null : Virex.Windows.Dossier.Pieces(Store.Project(pi.Id)!, Store.DossierDonnees).FirstOrDefault();
            Verifier(e != null && avec?.Archive != null && avec.Motif?.Contains("positive ou nulle") == true
                     && avec.EtatEmission?.Texte.Contains("aujourd'hui, calcul impossible : La longueur développée doit être positive ou nulle.") == true
                     && avec.PrincipalTexte.Contains("3,364"),
                     $"note émise jointe : résultat émis gardé ({avec?.PrincipalTexte}), motif dans l'écart ({avec?.EtatEmission?.Texte}) {errE}{errX}{errI}");
            if (avec?.Emission is { } em) File.Delete(Path.Combine(Store.DossierDonnees, em.Archive));
            var sans = pi == null ? null : Virex.Windows.Dossier.Pieces(Store.Project(pi.Id)!, Store.DossierDonnees).FirstOrDefault();
            Verifier(sans != null && sans.Archive == null && sans.StatutJoint == "impossible : calcul impossible : La longueur développée doit être positive ou nulle." && sans.Resultat?.keyResults.Count == 0,
                     $"sans archive : la pièce reste, avec son motif ({sans?.StatutJoint})");
        }

        // T. V-03 : note émise avant le bilan d'eau (ancienne clé « Eau ajoutée ») importée et jointe ; l'écart est signalé, l'ancien chiffre reste
        journal.Add("T · note émise avant V-03, importée (bilan d'eau)");
        {
            var src = Dossier("t-v03-source"); Store.ChargerDepuis(src);
            var p = new Project { Name = "CTA essai V-03 (fictive)" };
            var c = new SavedCalc { CalculatorId = "vent.evolutions-air", Title = "CTA essai", Indice = "A" };
            p.Calcs.Add(c); Store.D.Projects.Add(p); Store.Save();
            var r = Virex.Windows.Dossier.Calculer(c)!.Value.r;
            // Résultats figés comme les rendait la version d'avant V-03 (une seule clé d'eau, 6,59 kg/h)
            var anciens = Virex.Windows.Dossier.Figer(r).Where(k => !k.Label.StartsWith("Eau injectée") && k.Label != "Condensats").ToList();
            anciens.Insert(3, new ResultatFige { Label = "Eau ajoutée (+) / condensée (−)", Value = "6,59", Unit = "kg/h" });
            var octets = "%PDF témoin : note CTA d'avant V-03"u8.ToArray();
            var (e, errE) = Store.Emettre(octets, anciens, Virex.Windows.Dossier.Statut(r), c.Title, c.Indice, new(), c.Comment, c.Id, p.Id);
            var (txt, errX) = Store.ExporterAffaire(p.Id);
            Store.ChargerDepuis(Dossier("t-v03-destination"));
            var (pi, errI) = Store.ImporterAffaire(txt ?? "");
            var pc = pi == null ? null : Virex.Windows.Dossier.Pieces(Store.Project(pi.Id)!, Store.DossierDonnees).FirstOrDefault();
            Verifier(e != null && pc?.Archive != null && Pareil(pc.Archive, octets)
                     && pc.Emission?.Resultats.Any(k => k.Label == "Eau ajoutée (+) / condensée (−)" && k.Value == "6,59") == true
                     && pc.EtatEmission is { Alerte: true } et && et.Texte.Contains("diffère de l'émission") && et.Texte.Contains("résultats"),
                     $"note d'avant V-03 : PDF joint à l'octet près, ancien résultat d'eau gardé, écart signalé ({pc?.EtatEmission?.Texte}) {errE}{errX}{errI}");
        }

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
