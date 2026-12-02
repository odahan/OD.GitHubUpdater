# OD.GitHubUpdater — Spécification simplifiée

| | |
|---|---|
| Révision | 0.2 — remplace intégralement la pré-spécification 0.1 |
| Date | 1er décembre 2026 |
| Cible | V1.0 |
| Statut | Proposition à valider avant réalisation |
| Méthode | SAW 3.2 — SDD Another Way |
| Technologie | C#, .NET 10, Windows |
| Distribution | Un package NuGet : `OD.GitHubUpdater` |

> Delivery details are maintained in [the detection lot](../specs/001-feasibility-detection/SPEC-001.md), [the installation lot](../specs/002-installation/SPEC-002.md), and [the delivery lot](../specs/003-delivery/SPEC-003.md) under decision [D-002](../LEDGER.md#d-002--keep-release-hardening-and-verification-simple). The original V1 purpose and scope below remain the baseline.

## 1. Objet

Permettre à une application .NET open source distribuée sous la forme d'un EXE autonome de détecter et d'installer une nouvelle version publiée dans les releases publiques de son dépôt GitHub.

**Un dépôt, une release, un EXE, une mise à jour.**

La bibliothèque doit être simple à intégrer, à maintenir et à utiliser. Elle mutualise le code nécessaire à la mise à jour sans imposer de framework, d'infrastructure de publication ou d'architecture à l'application hôte.

Une fonctionnalité qui ne contribue pas directement à ce scénario n'entre pas dans la V1.

## 2. Périmètre

La V1 prend en charge :

- Les dépôts publics de GitHub.com, sans authentification.
- Les applications Windows .NET 10 réellement distribuées sous la forme d'un unique EXE self-contained single-file, installées dans un dossier local NTFS accessible en écriture à l'utilisateur.
- La recherche de la dernière release stable, le téléchargement consenti, le remplacement de l'EXE et son redémarrage.
- Les applications graphiques ou console, indépendamment de leur framework d'interface.

Le support des ZIP, des distributions multifichiers, des installateurs, des dépôts privés, des autres plateformes et des canaux de préversions est hors périmètre. Aucun mécanisme générique n'est développé pour préparer ces évolutions.

L'application demeure responsable de son propre cycle de vie, de ses données et de la compatibilité des binaires qu'elle publie.

## 3. Publication sur GitHub

Le développeur utilise le mécanisme habituel de GitHub Releases. Aucune action GitHub particulière, aucun serveur, aucun token, aucun manifeste ni fichier compagnon de signature n'est requis.

Trois conventions suffisent :

1. Publier une release stable désignée comme dernière release par GitHub.
2. Utiliser un tag numérique tel que `v1.4.2` ou `1.4.2`.
3. Attacher à la release l'EXE dont le nom est connu de l'application.

Exemple :

```text
Dépôt : odahan/OD.EditMediaInfo
Tag   : v1.4.2
Asset : OD.EditMediaInfo.exe
```

Le nom de l'asset est stable d'une release à l'autre. Si plusieurs architectures sont distribuées, chaque build configure explicitement son propre asset (par exemple `MonApp-win-x64.exe`). La bibliothèque ne déduit pas le bon binaire à partir du premier EXE rencontré.

Le numéro de version de l'application et son tag GitHub doivent correspondre. Cette cohérence et le choix de l'architecture relèvent de la publication.

## 4. Fonctionnement

### 4.1 Recherche

Au démarrage normal, après l'initialisation de l'application, celle-ci demande à la bibliothèque de vérifier si une mise à jour existe.

La bibliothèque appelle, si l'échéance le permet :

```http
GET https://api.github.com/repos/{owner}/{repository}/releases/latest
```

Elle fournit les en-têtes REST nécessaires, notamment un `User-Agent`, et utilise une version d'API GitHub supportée, fixée dans son code.

Elle exploite uniquement les métadonnées nécessaires : tag, indicateurs de release stable, URL de la release, nom, URL de téléchargement, taille et empreinte de l'asset.

La release doit être stable et sa version strictement supérieure à celle en cours. L'asset configuré doit exister de manière non ambiguë et être disponible. Si ces conditions ne sont pas satisfaites, aucune installation n'est proposée.

La bibliothèque utilise `System.Version`, pas une comparaison lexicographique. Les versions stables numériques à trois ou quatre composantes sont acceptées ; une quatrième composante absente vaut zéro. Le préfixe `v` ou `V` et les métadonnées de build après `+` sont retirés pour la comparaison. Les préversions, tags non numériques et formats invalides sont refusés ; une application de développement peut fournir explicitement sa version stable de référence si nécessaire.

L'endpoint `latest` est utilisé tel quel : aucune recherche dans l'historique des releases, même si la release désignée ne convient pas.

### 4.2 Fréquence

Un unique paramètre `CheckInterval` de type `TimeSpan` définit la fréquence des vérifications automatiques.

| Valeur | Comportement |
|---|---|
| `TimeSpan.Zero` | À chaque lancement |
| `TimeSpan.FromDays(7)` | Tous les sept jours (défaut) |
| `TimeSpan.FromDays(30)` | Tous les trente jours |

Toute durée positive est acceptée ; les durées négatives sont invalides. Une vérification manuelle peut ignorer l'intervalle. Pour désactiver la vérification automatique, l'hôte ne l'appelle pas.

La bibliothèque mémorise uniquement la date UTC de la dernière tentative, dans un petit fichier local sous `%LOCALAPPDATA%/OD.GitHubUpdater/`, identifié par le dépôt, l'asset et le chemin de l'EXE. Le premier lancement vérifie immédiatement. Une date absente, invalide ou située dans le futur est considérée comme non renseignée.

La date est enregistrée au moment de la tentative réseau, succès ou échec, afin de ne pas multiplier les requêtes en cas d'indisponibilité. Une erreur de persistance ne doit pas bloquer l'application. Aucun cache de release, timer, service résident, backoff exponentiel ou gestionnaire de préférences n'est nécessaire.

### 4.3 Proposition

Lorsqu'une mise à jour est disponible, la bibliothèque retourne les versions actuelle et distante ainsi que le lien vers la release. L'application hôte affiche une proposition dans sa propre interface, par exemple :

> La version 1.4.2 est disponible. Vous utilisez actuellement la version 1.3.8.
> Voulez-vous télécharger et installer la nouvelle version ? L'application redémarrera.

Deux réponses : **Mettre à jour** ou **Plus tard**.

En cas de refus, aucune action supplémentaire. La prochaine recherche automatique intervient à l'échéance normale. Aucun système de versions ignorées, de reports spécifiques ou de préférences utilisateur n'est fourni par la bibliothèque.

### 4.4 Téléchargement et remplacement

Après accord de l'utilisateur :

1. Télécharger le nouvel EXE dans un fichier de travail distinct de l'EXE courant.
2. Vérifier sa taille et son empreinte SHA-256 d'après les métadonnées GitHub.
3. Vérifier auprès de l'hôte que l'application peut quitter proprement, notamment après sauvegarde de ses données.
4. Démarrer le processus auxiliaire décrit ci-dessous, puis laisser l'hôte terminer normalement.
5. Le processus auxiliaire attend la fermeture effective de l'application, remplace l'EXE, conserve une sauvegarde de l'ancien et lance la nouvelle version.

Aucun téléchargement de binaire sans consentement. Aucun remplacement en place pendant l'exécution. Aucun arrêt forcé du logiciel.

## 5. Contrat d'intégration

Un seul package NuGet et une seule bibliothèque, sans dépendance NuGet de production. Pas de package WPF, d'Octokit, de framework MVVM, de conteneur DI ni de bibliothèque de versionnement imposés.

### 5.1 Configuration

| Paramètre | Obligation | Défaut |
|---|---|---|
| `Owner` | Obligatoire | — |
| `Repository` | Obligatoire | — |
| `AssetName` | Obligatoire | — |
| `CurrentVersion` | Facultatif | Version informative de l'assembly d'entrée |
| `CheckInterval` | Facultatif | 7 jours |

`CurrentVersion` surcharge la version obtenue automatiquement si la convention de l'application le nécessite. Ne jamais utiliser la version de l'assembly de la bibliothèque. Une configuration ou une version locale invalide doit produire un diagnostic explicite.

Le chemin de l'EXE courant est obtenu par `Environment.ProcessPath`, sans paramètre de destination fourni par l'intégrateur. Un EXE renommé par l'utilisateur reste mis à jour sous son nom local.

### 5.2 API publique envisagée

Trois opérations suffisent :

| Opération | Rôle |
|---|---|
| `TryHandleUpdateMode(args, options)` | Traiter le mode auxiliaire avant toute initialisation normale ; retourne `true` si le processus doit s'arrêter sans démarrer l'application. |
| `CheckAsync(force = false, ...)` | Vérifier les échéances et GitHub ; `force: true` permet une recherche manuelle. |
| `InstallAsync(update, canClose, ...)` | Télécharger, vérifier, demander si la fermeture est possible, préparer et démarrer l'auxiliaire. |

Les signatures sont indicatives ; l'implémentation doit préserver cette faible surface publique.

`CheckAsync` retourne un résultat simple distinguant `NotDue`, `UpToDate`, `UpdateAvailable` et `Failed`. Le résultat contient le candidat à la mise à jour lorsqu'il existe, ou un diagnostic en cas d'échec. `InstallAsync` retourne `ReadyToExit`, `Cancelled` ou `Failed`, avec diagnostic si nécessaire. `ReadyToExit` ne signifie pas que le remplacement a déjà réussi.

Le candidat est produit par la bibliothèque et réutilisé tel quel ; l'API d'installation n'accepte ni URL arbitraire ni chemin de destination libre.

Les opérations réseau sont asynchrones et acceptent un `CancellationToken`. Une progression de téléchargement facultative via `IProgress<T>` peut être fournie par l'hôte. L'annulation s'applique jusqu'au démarrage de l'auxiliaire ; ensuite, celui-ci termine ou abandonne proprement.

### 5.3 Exemple d'intégration

Configuration commune au démarrage normal et au mode auxiliaire :

```csharp
var options = new UpdateOptions
{
    Owner = "odahan",
    Repository = "OD.EditMediaInfo",
    AssetName = "OD.EditMediaInfo.exe"
};

// Au point d'entrée, avant UI, DI, mutex single-instance et code métier.
if (GitHubUpdater.TryHandleUpdateMode(args, options))
    return;

// Démarrage normal de l'application...
```

Puis, après démarrage de l'interface (ou au moment approprié pour une console) :

```csharp
var updater = new GitHubUpdater(options);
var check = await updater.CheckAsync();

if (check.Update is { } update && await ConfirmUpdateAsync(update))
{
    var result = await updater.InstallAsync(update, CanCloseAsync);

    if (result.Status == InstallStatus.ReadyToExit)
        CloseApplication();
    else if (result.Status == InstallStatus.Failed)
        ShowError(result.Error);
}
```

`ConfirmUpdateAsync`, `CanCloseAsync`, `CloseApplication` et `ShowError` sont des fonctions de l'hôte, à adapter à son interface. `CanCloseAsync` intervient après le téléchargement, avant le lancement de l'auxiliaire : elle gère le travail en cours et les sauvegardes. Une fois la fermeture autorisée et l'auxiliaire lancé, l'hôte doit effectivement quitter, sans nouvelle demande de confirmation susceptible de l'annuler. Il reste maître de la fermeture et la bibliothèque n'appelle pas `Environment.Exit` à sa place.

Pour WPF, l'exemple livré doit montrer comment placer le traitement auxiliaire dans le véritable point d'entrée STA, avant le bootstrap normal. Aucun framework graphique n'est imposé. L'exemple ci-dessus est un contrat d'intention, pas une API déjà compilée.

Une erreur de recherche automatique reste discrète ; l'hôte peut exploiter le diagnostic. Une recherche manuelle distingue échec, absence de mise à jour et mise à jour disponible. Un échec après accord de l'utilisateur doit être signalé.

## 6. Réalisation technique

### 6.1 Architecture

Utiliser les API standard de .NET : `HttpClient`, `System.Text.Json`, `System.Version`, `System.IO`, `System.Diagnostics`, `System.Security.Cryptography`.

Une façade publique `GitHubUpdater`, ses options, ses résultats et quelques classes internes si nécessaire. Séparer simplement la lecture de GitHub, le téléchargement et le remplacement local. Aucun découpage imposé en couches, interfaces systématiques, microprojets ou moteur de politiques.

Le package cible `net10.0` et réserve le remplacement à Windows, avec contrôle explicite de la plateforme. La cible initiale ne constitue pas un engagement de compatibilité avec .NET Framework ou les versions précédentes de .NET.

### 6.2 Remplacement de l'EXE

Windows empêche normalement le remplacement d'un EXE encore utilisé. Un second processus est donc nécessaire.

Le mécanisme retenu est une copie temporaire de l'EXE courant, qui contient déjà le code de la bibliothèque. Elle est lancée avec un argument réservé, par exemple `--od-update-apply`, et ne démarre ni l'interface ni la logique métier.

- Créer un dossier de travail unique, identifiable, à côté de l'EXE courant, donc sur le même volume. Y placer la copie auxiliaire (de même nom que l'EXE courant), le nouveau binaire et les quelques informations locales nécessaires : identité du processus parent, taille et hash attendus, hash du binaire initial et répertoire de travail d'origine.
- Lancer la copie avec `ProcessStartInfo` et `ArgumentList`, sans shell. Si le lancement échoue, l'hôte ne quitte pas.
- L'auxiliaire déduit la cible du dossier parent de son propre dossier de travail réservé et de son propre nom ; il refuse les dispositions non conformes, chemins réseau et liens de réanalyse non supportés. Aucun chemin de remplacement n'est issu de GitHub ou accepté comme destination libre.
- Attendre la fin du processus parent (PID et identité de démarrage, attente bornée à 30 secondes ; en cas de doute sur l'identité, abandon). Ne tuer aucun processus. Sous le verrou de remplacement, revalider le fichier téléchargé et refuser le remplacement si la cible a changé depuis la préparation (hash initial différent).
- Utiliser `File.Replace` avec une sauvegarde unique de l'ancien EXE dans le dossier de travail. Ne jamais procéder par suppression préalable de la cible.
- Relancer l'EXE installé au chemin d'origine, avec son répertoire de travail d'origine, sans rejouer les arguments métier du lancement précédent.

L'hôte utilise une seule instance active pour la V1 et doit empêcher les lancements concurrents autant que possible ; son éventuel mutex est court-circuité en mode auxiliaire. La bibliothèque interdit deux préparations simultanées dans un même processus et deux remplacements simultanés d'une même installation (mutex nommé dérivé du chemin cible, acquis par l'auxiliaire avant de remplacer). La revalidation de l'EXE initial sous ce verrou empêche une préparation devenue obsolète d'écraser une version déjà installée. Une instance concurrente ou un fichier verrouillé entraîne un abandon borné plutôt qu'un arrêt forcé. Aucun gestionnaire de parc ou protocole général de coordination multi-instance.

Le détail du passage de relais est à valider sur un vrai EXE WPF single-file avant de figer l'implémentation. Ne pas ajouter de protocole IPC complet ou de journal transactionnel pour ce seul besoin.

### 6.3 Précautions minimales

- HTTPS avec validation TLS standard ; URL de téléchargement initiale GitHub et redirections HTTPS limitées aux hôtes GitHub/CDN autorisés. Aucun secret ni désactivation des contrôles de certificat.
- Téléchargement en flux dans un fichier temporaire, taille maximale raisonnable fixée en interne (1 Gio pour la V1), délais bornés (15 s pour les métadonnées, 30 min pour le téléchargement au maximum). Pas de retry automatique agressif.
- Taille et SHA-256 GitHub obligatoires, vérifiés après téléchargement et avant remplacement. Une empreinte absente ou incorrecte interdit l'installation automatique.
- Droits normaux de l'utilisateur exclusivement : aucune élévation UAC, aucun service, aucun script externe. Si le dossier n'est pas accessible en écriture, proposer la mise à jour manuelle depuis GitHub.
- Les erreurs réseau (dont les quotas GitHub), disque, antivirus ou partage de fichier ne doivent pas faire planter l'application. Aucun fichier métier n'est manipulé.

L'empreinte GitHub vérifie l'intégrité de l'asset sélectionné ; elle ne protège pas contre la compromission du compte de publication GitHub. La V1 fait confiance à ce canal de publication. Elle n'introduit ni signature cryptographique indépendante, ni gestion de clés, ni validation Authenticode spécifique.

### 6.4 Échec et sauvegarde

Avant le remplacement, toute annulation ou erreur laisse l'EXE initial intact. Si une erreur survient lors du remplacement, inspecter l'état des fichiers et conserver les éléments utiles ; ne pas supposer qu'une exception de `File.Replace` garantit l'intégrité de la cible.

Après un remplacement réussi, conserver l'ancien EXE sous un nom de sauvegarde non exécutable. Si le lancement de la nouvelle version échoue, conserver cette sauvegarde et signaler le chemin permettant une restauration manuelle. Aucune validation applicative du démarrage, aucun rollback automatique et aucune reprise automatique d'installation interrompue en V1.

L'auxiliaire signale un échec survenu après la fermeture de l'hôte, au minimum par un diagnostic local et un message Windows simple (API système, sans dépendance à WPF). La sauvegarde reste accessible même si la nouvelle application ne peut plus démarrer.

Au prochain démarrage normal, nettoyer uniquement les fichiers temporaires créés par la bibliothèque et qui ne sont plus utilisés. La copie auxiliaire ne peut être supprimée pendant sa propre exécution. Conserver la sauvegarde du dernier remplacement réussi ; les sauvegardes antérieures identifiées peuvent être supprimées après un nouveau remplacement réussi. En cas d'état incertain, préserver les fichiers de secours plutôt que les supprimer. Aucun balayage des dossiers de l'utilisateur.

Procédure manuelle documentée : fermer l'application, conserver si nécessaire l'EXE défaillant, copier/renommer l'ancienne sauvegarde au nom de l'EXE d'origine, puis relancer.

La V1 n'offre pas de garantie de récupération automatique après un arrêt brutal, une coupure électrique ou un défaut de la nouvelle version. Elle ne restaure jamais les données applicatives.

## 7. Critères d'acceptation

La bibliothèque est considérée opérationnelle lorsque les scénarios suivants sont démontrés :

| Scénario | Résultat attendu |
|---|---|
| Première exécution / échéance atteinte | Recherche réelle sur GitHub sans blocage du démarrage. |
| Intervalle non échu / recherche manuelle | Pas d'appel automatique prématuré ; recherche forcée possible. |
| Version égale, antérieure, préversion, tag ou asset invalide | Aucune installation proposée. |
| Version plus récente ; utilisateur refuse | Aucun téléchargement du binaire ni modification de l'EXE. |
| Réseau indisponible, quota, timeout | Application utilisable ; diagnostic disponible. |
| Téléchargement annulé, incomplet ou hash incorrect | EXE initial inchangé ; aucun remplacement. |
| L'hôte refuse de quitter | Aucun auxiliaire de remplacement démarré. |
| Mise à jour nominale | L'EXE courant est fermé, remplacé et la nouvelle version lancée ; sauvegarde présente. |
| EXE renommé ou chemin avec espaces / Unicode | Nom et chemin locaux préservés. |
| Dossier non accessible, disque plein, processus concurrent ou EXE verrouillé | Abandon propre, diagnostic et préservation des fichiers de secours. |
| Échec de relance ou remplacement interrompu | Pas de déclaration mensongère de succès ; sauvegarde conservée lorsqu'elle existe ; restauration manuelle documentée. |
| Démarrage auxiliaire d'une application WPF single-instance | Aucun démarrage de l'UI normale ni activation de la première instance. |
| Consommation du NuGet | Une application de démonstration le référence sans aucune dépendance NuGet transitive de production. |

Tester réellement le passage de deux versions single-file sur Windows. Valider au minimum Windows x64 ; ne déclarer une autre architecture supportée qu'après un test réel. Les tests de logique pure peuvent utiliser des réponses GitHub simulées. Une mise à jour réelle depuis une release publique est nécessaire avant publication V1.

## 8. Réalisation et livrables

Trois lots suffisent, selon SAW 3.2 :

| Lot | Contenu et gate essentielle |
|---|---|
| 1 — Faisabilité et détection | Vérifier l'API GitHub, la comparaison et la fréquence ; démontrer le passage de relais par copie d'un EXE single-file. |
| 2 — Installation | Téléchargement, contrôles, remplacement, relance, sauvegarde et échecs principaux ; mise à jour réelle N vers N+1. |
| 3 — Livraison | Tests, package NuGet, exemple d'intégration WPF, exemple console minimal et pilote dans une application existante. |

Les lots utilisent le bootstrap, les gates, findings et ledger de la méthode en vigueur. Aucun framework supplémentaire de gestion de projet n'est introduit.

Livrables : sources de la bibliothèque, tests, un package NuGet, exemples d'intégration et un README court couvrant l'intégration, la publication et la restauration manuelle. La licence MIT est proposée, à confirmer avant publication.

## 9. Références techniques

- [GitHub REST API — Releases](https://docs.github.com/en/rest/releases/releases)
- [GitHub REST API — Release assets](https://docs.github.com/en/rest/releases/assets)
- [GitHub REST API — Rate limits](https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api)
- [Microsoft Learn — Single-file deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview)
- [Microsoft Learn — File.Replace](https://learn.microsoft.com/en-us/dotnet/api/system.io.file.replace?view=net-10.0)

## 10. Principe de clôture

La bibliothèque est terminée lorsque l'intégration dans une application .NET autonome exige seulement une configuration courte, le traitement du mode auxiliaire et un appel de vérification suivi, si l'utilisateur l'accepte, de l'installation.

Ne pas anticiper les évolutions futures. Les arbitrages de cette révision sont : .NET 10 et Windows pour la V1, un seul NuGet sans UI dédiée, versions numériques, fréquence hebdomadaire par défaut, confiance dans GitHub avec SHA-256, copie temporaire de l'EXE courant et sauvegarde pour restauration manuelle. Ils restent soumis à validation par le porteur du projet.
