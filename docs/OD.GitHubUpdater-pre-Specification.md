# OD.GitHubUpdater — Spécification fonctionnelle et technique

| Attribut | Valeur |
| --- | --- |
| Projet | OD.GitHubUpdater (nom de travail) |
| Révision documentaire | 0.1 |
| Cible produit | V1.0 |
| Date | 29 novembre 2026 |
| Statut | Spécification initiale à valider avant implémentation |
| Méthode de réalisation | SAW 3.2 — SDD Another Way |
| Plateforme | Windows, .NET 10 |
| Distribution | Packages NuGet et sources open source |

## 1. Objet et motivation

OD.GitHubUpdater fournit aux applications Windows .NET distribuées sous forme d'un exécutable autonome un mécanisme mutualisé de recherche, de téléchargement et d'installation des nouvelles versions publiées dans les releases publiques de leur dépôt GitHub.

Le besoin initial concerne notamment les utilitaires open source de l'auteur, dont OD.EditMediaInfo, TextAid et HarmoTools. La bibliothèque doit néanmoins être générique : elle ne doit contenir aucune dépendance à ces produits ni à leur propriétaire GitHub.

L'utilisateur final conserve son mode d'utilisation actuel : il télécharge un seul fichier EXE, le place dans un répertoire de son choix et l'exécute. L'ajout d'une capacité de mise à jour ne doit pas transformer cette distribution en produit installé, ni nécessiter un serveur de mise à jour dédié.

La proposition de valeur est volontairement étroite : **GitHub Releases, un EXE, une mise à jour.**

Les termes DOIT, NE DOIT PAS et DEVRAIT expriment respectivement une exigence obligatoire, une interdiction et une recommandation. Les exemples de code sont des contrats d'intention, pas des API déjà implémentées.

## 2. Périmètre de la V1

### 2.1 Inclus

- Dépôts publics GitHub.com, sans authentification ni token.
- Exécutables Windows .NET 10, publiés en `SelfContained=true` et `PublishSingleFile=true`, réellement distribuables sous la forme d'un fichier unique.
- Architectures Windows x64 et ARM64, avec sélection explicite de l'asset adapté au processus exécuté.
- Recherche automatique à l'utilisation de l'application et recherche manuelle.
- Canal stable uniquement ; comparaison SemVer.
- Présentation des informations de release, choix de l'utilisateur, téléchargement avec progression et annulation.
- Vérification obligatoire de la taille et de l'empreinte SHA-256 ; politique de signature indépendante configurable.
- Auto-remplacement par exécution d'une copie temporaire de l'application actuelle, fermeture coopérative, sauvegarde, redémarrage et validation du démarrage.
- Récupération des transactions interrompues dans les limites définies à la section 12.
- Bibliothèque Core sans UI et package WPF optionnel, avec application de démonstration et tests.
- Documentation d'intégration, de publication, de sécurité et de récupération manuelle.

### 2.2 Exclus de la V1

- Linux, macOS, Android, iOS ; MSIX, MSI, ClickOnce, installateurs classiques.
- GitHub Enterprise Server, dépôts privés, authentification OAuth, PAT.
- Archives ZIP, packages multifichiers, mises à jour différentielles, patch binaires, dépendances externes à remplacer.
- Mise à jour forcée, silencieuse sans consentement, service Windows, tâche planifiée ou agent permanent.
- Élévation automatique UAC, installations multi-utilisateurs, mise à jour à travers un partage réseau.
- Canaux beta/nightly, sélection historique parmi toutes les releases, rétrogradation volontaire.
- Mise à jour transactionnelle générique des bases de données et des données métier.
- Infrastructure de télémétrie, tableau de bord de parc, gestion des licences.

Une extension du périmètre nécessite une décision explicite et ne doit pas être introduite par anticipation.

## 3. Invariants architecturaux

| ID | Invariant |
| --- | --- |
| INV-01 | L'application distribuée reste un EXE unique. Aucun updater séparé n'est requis à l'installation. |
| INV-02 | Aucun serveur, secret GitHub, service résident supplémentaire ou compte utilisateur externe. |
| INV-03 | Toute opération réseau est asynchrone, annulable et bornée ; elle ne bloque pas le démarrage normal. |
| INV-04 | Aucun téléchargement automatique du binaire ni remplacement sans consentement explicite. |
| INV-05 | Aucun exécutable distant n'est lancé avant validation complète des contrôles configurés. |
| INV-06 | Aucun remplacement avant fermeture effective de toutes les instances concernées. |
| INV-07 | Toute erreur avant le remplacement laisse le binaire courant intact. |
| INV-08 | Aucun downgrade proposé par le canal normal ; seul le rollback interne peut restaurer la version antérieure. |
| INV-09 | Core ne dépend d'aucune bibliothèque graphique ni de l'application hôte. |
| INV-10 | Le mode auxiliaire est traité avant WPF, DI, mutex single-instance et initialisation métier. |
| INV-11 | Les données utilisateur ne sont jamais modifiées ou supprimées par Core. |
| INV-12 | Aucun privilège supérieur à celui de l'application hôte n'est demandé ; une installation non accessible en écriture reste manuelle. |
| INV-13 | Un état de transaction incohérent ne doit jamais provoquer une suppression aveugle ou une installation non vérifiée. |
| INV-14 | Pas de scripts BAT/PowerShell, de commande shell construite à partir de données distantes ni de chemins fournis par une release. |
| INV-15 | Toute absence de garantie technique doit être signalée ; aucune promesse d'atomicité ou de récupération absolue. |

## 4. Architecture de la solution

### 4.1 Projets proposés

```text
OD.GitHubUpdater/
  src/
    OD.GitHubUpdater.Core/          # net10.0-windows
    OD.GitHubUpdater.Wpf/           # net10.0-windows, UseWPF
  samples/
    OD.GitHubUpdater.Sample.Wpf/
    OD.GitHubUpdater.Sample.Cli/
  tests/
    OD.GitHubUpdater.Core.Tests/
    OD.GitHubUpdater.IntegrationTests/
  docs/
```

La structure SAW 3.2 sera initialisée selon la version officielle de la méthode disponible dans le projet ; cette arborescence ne remplace ni ses fichiers de gouvernance ni son bootstrap.

### 4.2 Responsabilités

| Composant | Responsabilité |
| --- | --- |
| GitHubReleaseProvider | Appels HTTP, désérialisation, interprétation des réponses et quotas. |
| ReleaseSelector | Sélection de la release stable et de l'asset unique attendu. |
| VersionComparer | Normalisation et comparaison des versions. |
| UpdatePolicy | Fréquence, préférences, report, versions ignorées, backoff. |
| UpdateStateStore | Persistance atomisée des préférences et métadonnées de vérification. |
| UpdateDownloader | Téléchargement en flux, progression, limites, annulation. |
| IntegrityValidator | Taille, SHA-256, identité et architecture PE ; signature selon politique. |
| UpdateCoordinator | Orchestration de la préparation et coordination avec l'hôte. |
| UpdateBootstrapper | Détection du mode auxiliaire et validation post-update. |
| UpdateExecutor | Attente des processus, remplacement, relance, rollback. |
| TransactionStore | Journal durable et récupération conservatrice. |
| InstallationLock | Exclusion mutuelle par chemin d'installation. |
| WPF | Dialogues, ViewModels, localisation, intégration Dispatcher. |

Ces noms sont indicatifs. Éviter la multiplication de microprojets et d'interfaces sans justification ; conserver des frontières testables entre réseau, fichiers, processus, horloge et UI.

### 4.3 Choix techniques

- C# et SDK .NET 10 ; nullable reference types activés.
- `HttpClient`, `System.Text.Json`, `System.IO`, `System.Diagnostics`, `System.Security.Cryptography`.
- `NuGet.Versioning` pour la comparaison ; valider en amont la grammaire des versions acceptées afin de ne pas confondre les extensions NuGet et le contrat SemVer du produit.
- `CommunityToolkit.Mvvm` pour le package WPF.
- Pas d'Octokit, de framework d'installation ni de conteneur DI imposé au Core. Injection de dépendances possible mais non obligatoire.
- Utiliser `TimeProvider` pour rendre déterministes les tests de temporisation.
- `ILogger` optionnel via les abstractions standard ou mécanisme équivalent minimal ; aucune remontée distante.
- Aucun recours à `Assembly.Location` pour identifier l'EXE single-file : utiliser `Environment.ProcessPath`.
- Licence open source permissive proposée : MIT, à confirmer avant publication.

## 5. Contrat de publication GitHub

### 5.1 Conventions

| Élément | Règle V1 |
| --- | --- |
| Dépôt | Public, identifié par `Owner` et `Repository`. |
| Tag | `vMAJOR.MINOR.PATCH` ou `MAJOR.MINOR.PATCH`. |
| Version du binaire | Cohérente avec le tag, idéalement issue de la même valeur de build. |
| Release | Publiée, non draft, non prerelease et désignée `latest`. |
| Asset | Fichier `.exe` explicitement attaché à la release, nom exact connu du client. |
| Digest | `sha256:` suivi de 64 caractères hexadécimaux, fourni par l'API GitHub. |
| Notes | Markdown GitHub standard, traité comme contenu non fiable. |
| Signature | En mode signé, asset compagnon `<nom-exe>.sig.json` défini en section 9. |

Exemples d'assets :

```text
OD.EditMediaInfo.exe
OD.EditMediaInfo.exe.sig.json
```

ou, pour plusieurs architectures :

```text
MonApp-win-x64.exe
MonApp-win-x64.exe.sig.json
MonApp-win-arm64.exe
MonApp-win-arm64.exe.sig.json
```

Il est recommandé de conserver les noms d'assets stables entre versions. Le nom local du fichier peut être différent : le chemin de destination est celui de l'exécutable en cours d'exécution, jamais le nom reçu du serveur.

### 5.2 API REST

```http
GET https://api.github.com/repos/{owner}/{repo}/releases/latest
Accept: application/vnd.github+json
User-Agent: OD.GitHubUpdater/<version>
X-GitHub-Api-Version: 2026-03-10
```

La version d'API proposée devra être confirmée par le lot initial et centralisée ; ne pas la modifier silencieusement. Aucune valeur secrète n'est utilisée. Les segments de dépôt sont validés et encodés séparément ; l'hôte de l'API est fixe.

Métadonnées utilisées : `id`, `tag_name`, `name`, `body`, `html_url`, `published_at`, `draft`, `prerelease`, `assets[].id`, `name`, `state`, `size`, `digest`, `browser_download_url`.

`latest` désigne la release stable sélectionnée par GitHub et non le maximum SemVer de l'historique. La V1 respecte ce choix éditorial ; elle ne recherche pas une autre release si la version désignée est inexploitable ou inférieure à la version installée.

Sélection : correspondance exacte du nom de fichier configuré, asset `uploaded`, taille strictement positive et inférieure à la limite configurée, extension EXE, un seul résultat. Aucun choix heuristique du « premier EXE ». En cas d'ambiguïté ou de digest absent, ne pas proposer l'installation automatique ; le lien vers la release peut être proposé manuellement.

### 5.3 Réponses et limites HTTP

- `200` : analyser, valider, mettre à jour le cache et son ETag le cas échéant.
- `304` : réutiliser exclusivement le cache correspondant à la requête ; réévaluer les règles de version et de report. Si cache invalide, refaire une requête sans ETag.
- `404` : dépôt/release indisponible ou aucune release publique stable ; ne pas confondre systématiquement avec une absence de mise à jour.
- `403`/`429` : distinguer, quand les headers le permettent, limitation de débit et accès refusé ; respecter `Retry-After` et/ou `X-RateLimit-Reset`.
- `5xx`, DNS, TLS, timeout, JSON invalide : résultat d'échec typé, aucune installation.

Le quota primaire non authentifié est normalement de 60 requêtes par heure et par IP, partagé avec d'autres applications et machines derrière une même IP. ETag et fréquence basse limitent les appels ; ne pas supposer que les réponses conditionnelles non authentifiées sont exemptées du quota. Pas de boucle de retry agressive.

Les redirections du téléchargement sont bornées et validées à chaque saut : HTTPS uniquement, hôtes GitHub ou CDN officiels explicitement autorisés ; refuser les autres hôtes, IP littérales, identifiants dans les URL, changement vers HTTP et certificats invalides. La liste effective des hôtes doit être validée sur une release publique réelle. Aucun contournement de TLS.

## 6. Versionnement et choix de release

La version locale est fournie explicitement par l'hôte (préféré) ou extraite de `AssemblyInformationalVersionAttribute` de l'assembly d'entrée. Ne jamais utiliser la version de la bibliothèque updater elle-même. La version informative peut inclure `+<commit>` ; les métadonnées de build n'influencent pas la précédence.

- Supprimer au plus un préfixe `v`/`V` pour le tag distant.
- Valider et parser SemVer ; aucune comparaison de chaînes.
- Une release est éligible uniquement si sa version est strictement supérieure à la version locale et qu'elle ne constitue pas une préversion, indépendamment du flag GitHub.
- Une version locale de développement valide peut être comparée à une stable ; les tags distants non conformes donnent un diagnostic, pas une mise à jour forcée.
- `1.2.3.4`, tags datés non conformes ou versions illisibles sont rejetés en V1. Les applications historiques doivent harmoniser leurs conventions avant intégration.
- Vérifier la concordance entre version annoncée et version du binaire téléchargé, selon le contrat de publication retenu (métadonnées PE/version et, en mode signé, manifeste signé). Ne pas charger ou exécuter le PE pour lire ses métadonnées.

## 7. Politique de vérification et persistance

### 7.1 Modes

| Mode | Comportement |
| --- | --- |
| Disabled | Désactive toute recherche, y compris manuelle, via la politique de l'hôte. |
| Manual | Recherche manuelle uniquement. |
| OnStartup | Une tentative automatique par démarrage, sous réserve du backoff. |
| Daily | Après un délai de 24 h. |
| Weekly | Après un délai de 7 jours ; valeur proposée par défaut. |
| Monthly | Après un délai de 30 jours glissants. |
| Custom | Intervalle positif configurable par l'hôte. |

L'utilisateur peut désactiver la recherche automatique sans perdre la fonction manuelle. L'hôte peut désactiver complètement le mécanisme. Aucun timer global n'est imposé par Core : une application résidente peut appeler `CheckIfDueAsync` périodiquement. Les contrôles concurrents sont coalescés ou refusés proprement.

Le démarrage normal intervient avant toute vérification automatique, sauf pour la récupération locale d'une transaction existante. Pour une UI, déclencher après affichage de la fenêtre, sans bloquer le Dispatcher.

### 7.2 État local

Répertoire par défaut : `%LOCALAPPDATA%/OD.GitHubUpdater/<ApplicationId>/<InstallationId>/` ; `InstallationId` dérivé d'un chemin canonique de l'EXE, sans utiliser directement un segment de chemin non validé. Deux copies portables d'une même application ne partagent pas le journal ni le verrou. L'hôte peut fournir une racine d'état appropriée.

```json
{
  "schemaVersion": 1,
  "automaticCheckEnabled": true,
  "checkIntervalDays": 7,
  "lastAttemptUtc": "2026-11-29T01:30:00Z",
  "lastSuccessfulCheckUtc": "2026-11-29T01:30:00Z",
  "nextAllowedAttemptUtc": null,
  "skippedVersion": "1.4.1",
  "lastFailedUpdate": null,
  "etag": null
}
```

Le cache des métadonnées de release est distinct du journal de transaction. Les écritures sont sérialisées et remplacent un fichier temporaire validé ; une corruption des préférences peut conduire à des valeurs par défaut, mais une corruption du journal exige un traitement conservateur.

`lastSuccessfulCheckUtc` est avancé uniquement après réponse exploitable (y compris absence de nouvelle version et `304` valide). Un échec transitoire déclenche un backoff exponentiel borné, proposé : 15 min, 1 h, 6 h, puis 24 h, avec jitter ; un rate limit explicite peut imposer davantage. Le contrôle manuel ignore l'intervalle de vérification et la version ignorée mais respecte les limitations réseau explicites et l'exclusion mutuelle. Un changement important d'horloge ne doit pas bloquer indéfiniment les contrôles.

« Plus tard » reporte la sollicitation jusqu'à la prochaine échéance ; « Ignorer cette version » masque cette version en automatique, pas les suivantes. Une transaction ayant échoué doit également empêcher la reproposition automatique immédiate du même asset/version jusqu'à une version différente ou une action manuelle explicite.

## 8. Parcours utilisateur

1. L'application démarre normalement ; une vérification automatique est déclenchée si nécessaire, ou manuellement depuis About/Aide.
2. Si une version éligible est trouvée, l'hôte peut décider du moment opportun pour la notification.
3. Le dialogue présente le nom de l'application, les versions locale/distante, la date, la taille et les notes de release, avec lien vers GitHub.
4. Actions : **Mettre à jour**, **Plus tard**, **Ignorer cette version**. Aucune mise à jour avant consentement ; un bouton fermer équivaut à Plus tard.
5. En cas d'accord, téléchargement avec progression (octets, pourcentage quand connu), annulation et vérification. L'application reste utilisable tant que l'hôte le permet.
6. L'hôte est invité à sauvegarder ses données, vérifier les travaux en cours et autoriser la fermeture. Un refus ne doit pas fermer ni remplacer l'application.
7. L'auxiliaire exécute la transaction puis redémarre la nouvelle version. Pendant cette courte phase, un retour visuel ou un diagnostic est prévu ; Core reste sans dépendance UI.
8. La nouvelle version signale son démarrage validé. La transaction est confirmée, les fichiers temporaires éligibles sont supprimés.
9. En cas d'échec, message utile et non technique par défaut, journal local consultable, restauration si possible, sinon procédure manuelle et lien vers la release.

La vérification automatique échoue silencieusement côté UX pour les problèmes réseau ordinaires. La vérification manuelle distingue clairement « à jour », « aucune release exploitable », « indisponible » et « erreur ». Un échec après accord utilisateur ne doit pas rester silencieux.

## 9. Sécurité et téléchargement

### 9.1 Modèle de menace

Risques couverts : fichier incomplet, corruption, asset erroné, changement concurrent de release, redirection malveillante, installation dans le mauvais répertoire, exécution non autorisée, falsification d'un asset en mode signé, confusion de processus, données de transaction non valides.

Non couvert de manière absolue : poste déjà compromis par un acteur capable d'exécuter du code avec les mêmes droits ou davantage, compromission simultanée de la clé de signature et du canal de publication, défaut dans un binaire légitimement publié, révocation/rotation d'urgence de clés sans mise à jour du client. Le produit n'est pas une frontière de sécurité contre un administrateur local.

### 9.2 Téléchargement

- Télécharger exclusivement l'asset explicitement sélectionné, via HTTPS ; réponse en flux (`ResponseHeadersRead`), jamais intégralement chargée en mémoire.
- Utiliser un fichier `.partial` unique, créé sans écraser un fichier existant, dans un répertoire de staging de transaction protégé, sur le même volume que la cible pour la phase de remplacement.
- Vérifier l'espace disponible de façon indicative, gérer les erreurs réelles d'écriture. Prévoir au minimum le nouveau binaire, la copie auxiliaire et une marge pour la sauvegarde.
- Taille attendue issue de l'API, maximum configurable (défaut proposé : 1 Gio), arrêt dès dépassement, délais de connexion/inactivité/durée totale configurables et annulation coopérative.
- Comparer la taille réelle, calculer SHA-256, comparer avec `digest` ; valider la structure PE et l'architecture attendue, les métadonnées de version contractuelles. Aucune exécution pour inspection.
- Le hash doit être recalculé par l'auxiliaire immédiatement avant remplacement. Prévenir les modifications concurrentes au moyen de répertoires protégés, contrôle des liens et handles/verrous adaptés ; documenter les limites sous Windows.
- Vérifier aussi la signature quand la politique l'exige ; aucune bascule silencieuse vers un mode moins strict.
- Renommer le `.partial` en fichier préparé uniquement après validation complète ; ne jamais écrire directement dans l'EXE en cours.

### 9.3 Politiques de confiance

| Politique | Exigences |
| --- | --- |
| `GitHubDigest` | HTTPS + digest SHA-256 GitHub obligatoire. Ne garantit pas l'authenticité face à une compromission du compte de publication. |
| `PublisherSignature` | Toutes les exigences précédentes + signature indépendante obligatoire, clé publique épinglée. Recommandé pour les applications diffusées publiquement. |

Décision proposée : le mode signé est implémenté et testé avant V1.0 ; le mode digest seul reste disponible comme choix explicite pour les releases existantes. L'intégrateur choisit sa politique, sans option utilisateur permettant de contourner un contrôle après échec.

### 9.4 Format signé V1

Pour éviter la complexité d'un manifeste global de mise à jour, la signature indépendante est un asset compagnon du binaire. Le format proposé ci-dessous lie le binaire à son identité, sa release et sa destination logique ; une simple signature du fichier seul ne lie pas explicitement ces métadonnées.

```json
{
  "format": 1,
  "keyId": "publisher-2026",
  "algorithm": "ECDSA-P256-SHA256-P1363",
  "payload": "<base64 des octets UTF-8 du JSON signé>",
  "signature": "<base64 de la signature>"
}
```

Payload décodé (exemple) :

```json
{
  "format": 1,
  "applicationId": "OD.EditMediaInfo",
  "owner": "odahan",
  "repository": "OD.EditMediaInfo",
  "version": "1.4.2",
  "assetName": "OD.EditMediaInfo.exe",
  "rid": "win-x64",
  "size": 85472512,
  "sha256": "<64 caractères hexadécimaux>"
}
```

Signer exactement les octets UTF-8 du payload stockés dans l'enveloppe (sans re-sérialiser lors de la vérification). ECDSA courbe P-256, SHA-256, signature IEEE P1363 fixe de 64 octets ; clé publique au format SPKI. Implémentation avec les API .NET standard. `keyId` est un sélecteur d'une clé de confiance embarquée, pas une autorité en soi. Algorithme et format sont épinglés par le client. Taille d'enveloppe bornée (64 Kio proposés), JSON strict, champs obligatoires uniques, rejet des données mal formées ou ambiguës.

L'auxiliaire vérifie la signature avec la clé publique attendue et compare **tous** les champs d'identité, version, architecture, nom, taille et hash à la release sélectionnée, au produit configuré et au fichier réel. Aucun secret privé dans l'application, le dépôt, les logs ou les paramètres de ligne de commande. Les clés privées devraient être conservées indépendamment des identifiants de publication GitHub. Un outil de signature de release ou une procédure CLI documentée devra être livré ; ce n'est pas un composant installé chez l'utilisateur final.

La rotation nécessite de prédistribuer la nouvelle clé via une version signée par une clé encore approuvée ; plusieurs clés approuvées peuvent être configurées explicitement. Pas de téléchargement de clé non authentifiée. La signature de l'updater ne remplace pas Authenticode, SmartScreen, ni les politiques de sécurité Windows.

## 10. Préparation et auto-exécution

### 10.1 Principe

L'EXE actuel contient Core et son mode auxiliaire. L'application copie **son propre binaire actuel**, pas le fichier téléchargé, dans un répertoire de travail unique par transaction. Elle lance cette copie avec un argument réservé :

```text
Updater.exe --od-update-apply --transaction <identifiant>
```

La nouvelle version, une fois installée, est lancée avec :

```text
MonApp.exe --od-update-validate --transaction <identifiant>
```

Le protocole de démarrage et le schéma de journal doivent être compatibles entre versions consécutives et entre la version initiale de l'updater et les versions ultérieures supportées. Une rupture exige une stratégie de migration explicite ; ne pas publier un binaire non compatible avec les clients existants.

L'argument de transaction n'est pas un chemin de fichier ni une autorisation à lui seul. Le mode auxiliaire refuse les arguments non valides et les journaux non conformes. L'API ne doit pas devenir un outil générique de remplacement de fichiers arbitraires. Le bootstrap dispose de la configuration de confiance de l'application, du journal contrôlé, de l'identité de la cible et d'un canal IPC authentifié par la transaction.

### 10.2 Chemins et verrous

- Cible obtenue à partir de `Environment.ProcessPath` dans le processus hôte avant copie ; chemin absolu canonique, EXE local sur volume pris en charge.
- Préflight : droits d'accès, volume, fichier régulier, absence de point de réanalyse non pris en charge, identité du fichier, espace disque, capacité de relance et compatibilité du déploiement. V1 : NTFS local comme cible officiellement supportée ; autres volumes en mode manuel.
- Staging et backup dans un répertoire unique de transaction situé sur le même volume que la cible, de préférence sous le dossier de l'EXE ; création exclusive, accès limité au compte concerné, contrôle des chemins et des collisions. Aucun écrasement de backup préexistant.
- Copie auxiliaire dans un espace temporaire privé et unique (par exemple sous `%LOCALAPPDATA%`), avec ACL appropriées ; ne pas supposer qu'un dossier `%TEMP%` arbitraire est sûr. Interdire les chemins réseau, points de réanalyse suspects et traversées de répertoire.
- Mutex/verrou de transaction identifié par installation. Toutes les instances normales doivent participer à un protocole de coordination au démarrage et à la fermeture ; bloquer une nouvelle instance pendant la phase critique, sauf le processus de validation attendu. Une application ne fournissant pas ce contrat ne bénéficie pas du mode automatique robuste.
- L'auxiliaire vérifie l'identité du processus parent (PID et heure de création/handle) et attend son arrêt réel ; un PID seul ne suffit pas à cause de sa réutilisation.
- Les autres processus non coopératifs ou verrouillant la cible ne sont jamais tués arbitrairement : attente bornée et abandon propre.

### 10.3 Handshake

Canal IPC local, par exemple named pipe restreint au SID de l'utilisateur et doté d'un identifiant de session aléatoire ; validation des identités/processus attendus. Ne pas traiter une simple chaîne en ligne de commande comme un secret.

1. L'hôte valide l'asset, crée le journal, copie le binaire courant et lance l'auxiliaire via `ProcessStartInfo` (`UseShellExecute=false`, `ArgumentList`, chemins absolus, répertoire de travail explicitement défini).
2. L'auxiliaire ouvre et valide le journal, les fichiers, les identités et le canal, puis signale `Ready`.
3. L'hôte autorise la poursuite et quitte proprement après validation des hooks de fermeture. Si refus ou timeout, l'auxiliaire quitte sans remplacement.
4. L'auxiliaire attend le processus parent et toutes les instances coordonnées. Il possède ensuite le verrou exclusif de remplacement.

L'application ne doit jamais se fermer avant confirmation de la capacité de l'auxiliaire à prendre la main. Aucun `Environment.Exit` imposé par Core au processus principal ; la fermeture relève de l'hôte.

## 11. Transaction de remplacement et validation

### 11.1 Journal de transaction

Un identifiant aléatoire unique désigne chaque transaction. Le journal est local, versionné, écrit avant toute opération irréversible et actualisé de manière durable dans la mesure permise par le système de fichiers.

Il contient au minimum : schéma du protocole, identifiant de transaction et d'application, identité de l'installation, chemins absolus dérivés des emplacements autorisés, version et hash du binaire initial, version et hash attendus du nouveau binaire, identifiants GitHub de la release et de l'asset, référence de signature éventuelle, état courant, horodatages et informations de reprise. Les fichiers d'état ne contiennent ni clé privée ni jeton d'accès.

L'état déclaré du journal n'est jamais suffisant pour établir la réalité du remplacement : la récupération vérifie également l'existence, la taille et le hash des fichiers.

| État | Signification |
| --- | --- |
| `Preparing` | Téléchargement ou préparation en cours ; aucun remplacement. |
| `Prepared` | Nouveau binaire vérifié, journal et auxiliaire préparés. |
| `WaitingForExit` | Prise en main confirmée, fermeture de l'hôte attendue. |
| `Replacing` | Intention de remplacement persistée avant l'opération. |
| `Replaced` | Nouveau binaire en place, ancien binaire sauvegardé. |
| `Validating` | Nouvelle version lancée, validation attendue. |
| `Committed` | Démarrage validé, transaction confirmée. |
| `RollingBack` | Restauration en cours. |
| `RolledBack` | Ancienne version restaurée. |
| `Aborted` | Annulation avant remplacement ou échec sans modification. |
| `RecoveryRequired` | État non résoluble automatiquement sans risque. |

Chaque transition est explicitement validée. Un redémarrage de l'auxiliaire ne doit pas répéter aveuglément une opération déjà réalisée.

### 11.2 Remplacement

1. Détenir le verrou exclusif de transaction et confirmer la disparition des processus concernés.
2. Revalider le fichier original (identité et hash), le fichier préparé (hash, taille, signature selon politique), les chemins et le volume. Une modification inattendue annule la transaction.
3. Persister `Replacing` et les informations nécessaires à la récupération.
4. Utiliser `File.Replace(stagedPath, targetPath, backupPath)` sur le volume NTFS pris en charge, avec sauvegarde unique. Ne pas remplacer cette opération par une séquence naïve `Delete` / `Move`. Ne pas ignorer silencieusement les erreurs de métadonnées.
5. Vérifier la cible et la sauvegarde. Persister `Replaced` si les deux correspondent aux attentes.
6. Lancer la nouvelle version au chemin original, avec son nom local original et un répertoire de travail déterminé par l'hôte. Les arguments métier ne sont transmis que si l'hôte les a explicitement sélectionnés ; ne pas relancer une action sensible ou non idempotente implicitement.
7. Persister `Validating` et attendre le résultat du protocole de validation.

`File.Replace` est une primitive de remplacement avec sauvegarde, pas une garantie de transaction ACID ni de résistance absolue aux coupures d'alimentation. Une exception ne prouve pas nécessairement que rien n'a changé : inspecter les fichiers et reprendre selon la section 12. Les erreurs transitoires de partage de fichier peuvent faire l'objet de tentatives bornées, sans boucle infinie.

### 11.3 Contrat de démarrage validé

Le bootstrap normal détecte l'argument de validation, vérifie la transaction, applique le protocole de verrouillage réservé au nouveau processus et transmet le contexte à l'application hôte.

L'hôte signale `StartupSucceeded` seulement après initialisation de ses services essentiels et disponibilité effective de sa fonctionnalité principale. Pour WPF, cela implique au minimum une fenêtre principale créée et opérationnelle (ou un service résident effectivement initialisé dans le cas d'une application sans fenêtre permanente).

Le lancement d'un processus ou l'écoulement de quelques secondes n'est pas une preuve de réussite. Le signal est relié au processus attendu et à la transaction ; un signal inconnu, ancien ou invalide est ignoré.

Délai proposé : 60 secondes, configurable par l'intégrateur. En cas de fermeture prématurée, d'échec explicite ou d'absence de signal, tenter le rollback selon la politique ci-dessous. Ne jamais considérer un timeout seul comme une autorisation à tuer brutalement un processus.

Après réception du signal valide, persister `Committed` avant de supprimer la sauvegarde. Si le nettoyage échoue, il sera retenté sans invalider une mise à jour réussie.

Cette validation ne certifie pas l'absence de bugs fonctionnels ; elle constate un démarrage réussi selon le contrat de l'application.

## 12. Rollback, récupération et nettoyage

### 12.1 Rollback du binaire

Si la nouvelle version ne se lance pas, quitte avant validation ou signale un échec, et si la sauvegarde originale est vérifiée :

1. Demander la fermeture coopérative du nouveau processus s'il existe encore.
2. Attendre la fin effective de toutes les instances concernées, dans une limite configurée.
3. Vérifier le hash et l'identité de la sauvegarde.
4. Persister `RollingBack` puis restaurer le binaire précédent au chemin original par une opération de remplacement avec sauvegarde du fichier défaillant si nécessaire.
5. Confirmer l'identité du fichier restauré, persister `RolledBack` et relancer l'ancienne version au maximum une fois, avec un contexte de diagnostic ; empêcher la boucle de mise à jour automatique sur la même release.

Si la nouvelle version reste active et ne coopère pas, la V1 n'effectue pas de terminaison forcée : maintenir la sauvegarde, exposer le diagnostic et demander une fermeture manuelle. Si le rollback échoue, conserver les fichiers utiles et passer en `RecoveryRequired`.

### 12.2 Données utilisateur

Le rollback du binaire ne restaure pas automatiquement des données modifiées par la nouvelle version.

L'hôte doit garantir que la phase de validation du démarrage n'introduit pas de migration irréversible incompatible avec la version précédente, ou fournir une stratégie de sauvegarde/restauration adaptée. Des hooks `BeforeApply` et `AfterRollback` peuvent prendre en charge des opérations spécifiques au produit. Un hôte incapable de respecter ce contrat doit désactiver l'installation automatique au profit d'une mise à jour manuelle documentée.

Core ne sauvegarde ni ne supprime arbitrairement les données métier.

### 12.3 Récupération après interruption

Au démarrage normal, avant toute nouvelle transaction et avant les services susceptibles de modifier des données métier, inspecter les journaux non terminés concernant l'installation.

| Fichiers constatés | Action attendue |
| --- | --- |
| Ancien EXE intact, staging incomplet | Abandon de la transaction ; aucun remplacement. |
| Ancien EXE intact, staging valide, transaction interrompue | Ne pas relancer automatiquement l'installation ; demander un nouvel accord si nécessaire. |
| Nouvel EXE valide, sauvegarde ancienne valide, état non confirmé | Reprendre le protocole de validation si la situation et le verrou le permettent ; sinon restauration coopérative ou diagnostic. |
| Ancien EXE restauré, journal en cours de rollback | Confirmer la restauration après vérification ; éviter toute nouvelle écriture destructive. |
| Cible absente, sauvegarde valide | Restaurer uniquement si un processus auxiliaire ou une procédure de récupération est disponible et que les chemins sont sûrs. |
| Hash inattendu, sauvegarde absente ou journal corrompu | Aucune installation automatique ni suppression ; `RecoveryRequired`, intervention manuelle. |

Limite structurelle du modèle single-file sans agent permanent : si le poste est arrêté et que l'EXE original est absent ou inexécutable, le bootstrap de cet EXE ne peut pas se déclencher. La récupération automatique ne peut donc pas être garantie dans tous les scénarios. Conserver une copie auxiliaire et une sauvegarde identifiées tant que la transaction est incertaine ; fournir une procédure manuelle permettant de rétablir l'EXE, sans prétendre qu'un agent indépendant démarrera tout seul.

### 12.4 Nettoyage

- Supprimer les téléchargements partiels abandonnés et les fichiers temporaires dont l'identité et la propriété sont vérifiées.
- Ne supprimer la sauvegarde valide qu'après confirmation durable de la transaction, ou selon une action manuelle explicite.
- L'auxiliaire ne peut pas supprimer son propre EXE pendant son exécution sous Windows. Le nettoyage de sa copie est différé au prochain démarrage normal, ou effectué par le nouveau processus après disparition constatée de l'auxiliaire ; aucun script tiers permanent.
- Ne jamais parcourir ou purger récursivement un répertoire arbitraire. Préserver les transactions actives, les fichiers de récupération et les journaux requis pour diagnostiquer un échec.
- Limiter la conservation des logs et des fichiers sans intérêt à une politique documentée (proposition : 30 jours pour les journaux terminés). Aucun délai ne permet de supprimer automatiquement le seul binaire de secours d'une transaction incertaine.

## 13. Contrat public de la bibliothèque

### 13.1 Configuration conceptuelle

```csharp
var updater = new GitHubUpdater(new UpdateOptions
{
    ApplicationId = "OD.EditMediaInfo",
    Owner = "odahan",
    Repository = "OD.EditMediaInfo",
    CurrentVersion = "1.3.8",
    AssetName = "OD.EditMediaInfo.exe",
    RuntimeIdentifier = "win-x64",
    CheckInterval = TimeSpan.FromDays(7),
    TrustPolicy = UpdateTrustPolicy.PublisherSignature,
    TrustedPublicKeys = publisherKeys
});
```

`publisherKeys` désigne ici les clés publiques fournies par l'intégrateur, pas une variable fournie par le package. `ApplicationId`, dépôt, version, asset, RID et politique de confiance sont des paramètres validés. Une configuration invalide doit échouer explicitement à l'initialisation du composant, sans compromettre l'ouverture de l'application si l'intégrateur gère cet échec.

Les valeurs temporelles et la limite de taille sont configurables. La politique de sécurité est fixée par l'application et non modifiable depuis un dialogue utilisateur. L'architecture est celle du processus (`RuntimeInformation.ProcessArchitecture`), pas celle supposée du système hôte.

### 13.2 Opérations

| Opération conceptuelle | Contrat |
| --- | --- |
| `CheckIfDueAsync(ct)` | Applique préférences, échéance, backoff et cache. Retourne un résultat typé. |
| `CheckAsync(ct)` | Contrôle manuel avec contournement de l'intervalle et de la version ignorée, mais pas des limites de sécurité. |
| `SkipVersionAsync(version, ct)` | Persiste le choix utilisateur. |
| `PrepareUpdateAsync(candidate, progress, ct)` | Télécharge et valide une release ayant fait l'objet d'un accord ; retourne un handle de préparation, jamais un chemin libre à appliquer. |
| `ApplyPreparedUpdateAsync(preparation, host, ct)` | Revalide la préparation, coordonne l'hôte et l'auxiliaire, prépare la fermeture. |
| `UpdateBootstrapper.TryHandleUpdateModeAsync(...)` | Traite exclusivement le mode auxiliaire, retourne un statut permettant de terminer le processus sans initialiser le produit. |
| `UpdateBootstrapper.InitializeNormalStartup(...)` | Coordonne verrou, récupération et contexte de validation des démarrages normaux. |
| `ReportStartupSucceededAsync(...)` | Signale la validation à l'auxiliaire pour la transaction courante. |
| `ReportStartupFailedAsync(...)` | Signale un échec de démarrage lorsque l'hôte peut encore le faire. |

Le nom et la signature exacts de ces opérations seront figés lors du lot d'architecture. Les contrats fonctionnels ne doivent pas être réduits à un `bool` ou à `null` ambigu.

Exemples de résultats : `NotDue`, `Disabled`, `UpToDate`, `UpdateAvailable`, `Skipped`, `NoUsableRelease`, `RateLimited`, `NetworkUnavailable`, `InvalidMetadata`, `Busy`, `Cancelled`, `ManualInstallationRequired`, `SecurityValidationFailed`, `RecoveryRequired`. Les diagnostics internes peuvent inclure des détails et codes techniques ; l'UI décide de leur présentation.

Toutes les opérations longues acceptent un `CancellationToken` ; après transfert de responsabilité à l'auxiliaire et début de la phase critique, une annulation n'interrompt pas brutalement une écriture ou un rollback. Documenter précisément cette frontière.

### 13.3 Intégration de l'hôte

Exemple de structure WPF conceptuelle (le détail des signatures n'est pas définitif) :

```csharp
[STAThread]
public static int Main(string[] args)
{
    // Les options de confiance doivent être disponibles avant WPF/DI.
    var options = BuildUpdateOptions();

    var auxiliary = UpdateBootstrapper.TryHandleUpdateModeAsync(args, options)
        .GetAwaiter().GetResult();

    if (auxiliary.Handled)
        return auxiliary.ExitCode;

    using var startup = UpdateBootstrapper.InitializeNormalStartup(args, options);
    if (!startup.CanStart)
        return startup.ExitCode;

    var app = new App(startup);
    app.InitializeComponent();
    return app.Run();
}
```

L'appel synchrone au bootstrap auxiliaire est permis dans le point d'entrée STA, avant création du Dispatcher ; il ne doit ni effectuer une vérification réseau de routine dans le processus normal ni capturer un contexte UI. Le traitement asynchrone habituel intervient après démarrage. Pour WPF, configurer `StartupObject` et éviter les conflits avec le point d'entrée généré ; le sample doit démontrer la configuration correcte.

Contrat de cycle de vie de l'hôte : autoriser/refuser la fermeture, sauvegarder les données, demander une fermeture normale, annoncer la disponibilité effective, participer au verrou d'installation et définir les arguments de redémarrage. Un hôte peut fournir son propre dialogue et utiliser uniquement Core.

La bibliothèque ne prétend pas s'intégrer correctement avec dix lignes de code si l'application ne respecte pas son contrat de cycle de vie. Le package WPF doit cependant réduire au minimum le code récurrent des intégrations.

## 14. Package WPF

- Dialogues de disponibilité, vérification manuelle, progression, échec et résultat de mise à jour.
- ViewModels reposant sur `CommunityToolkit.Mvvm` ; aucune logique réseau, cryptographique ou de remplacement dans les vues.
- Respect du Dispatcher, annulation et commandes non réentrantes.
- Français et anglais dès la V1, ressources localisables ; langue par défaut issue de la culture UI, fallback anglais.
- Compatibilité avec les thèmes clair/sombre et la personnalisation par ressources WPF ; ne pas imposer une bibliothèque de thème externe.
- Texte et liens accessibles au clavier, dimensionnement DPI correct, progress bar déterminée/indéterminée selon l'information disponible.
- Notes de release présentées en texte ou Markdown restreint, sans HTML actif, scripts, chargement d'images distantes ni WebView nécessaire. Ouvrir seulement des liens HTTPS validés, à la demande de l'utilisateur.
- L'UI ne force jamais la fermeture de l'hôte et ne propose pas de passer outre un échec d'intégrité ou de signature.
- Une option de vérification automatique et une commande manuelle facilement intégrables à l'écran About. Aucune modification imposée à la fenêtre About de l'application.

## 15. Exigences non fonctionnelles

| ID | Exigence |
| --- | --- |
| NFR-01 | Aucun appel HTTP synchrone sur le thread UI ni attente réseau sur le chemin critique du démarrage normal. |
| NFR-02 | Téléchargement en flux : consommation mémoire indépendante de la taille totale de l'EXE. |
| NFR-03 | Délais, nombres de redirections et tentatives bornés ; état d'erreur observable. |
| NFR-04 | Logs structurés locaux, sans secrets ni données métier ; identifiant de transaction pour corrélation. |
| NFR-05 | Aucun réseau en mode auxiliaire : la préparation contient les données nécessaires aux validations locales et au remplacement. |
| NFR-06 | Aucun processus supplémentaire persistant après la fin de la transaction. |
| NFR-07 | Le nom et le chemin local de l'EXE restent inchangés après une mise à jour réussie. |
| NFR-08 | Compatibilité démontrée avec publication self-contained single-file, y compris les ressources WPF nécessaires ; les extractions internes du runtime .NET ne sont pas assimilées à un installateur. |
| NFR-09 | API publique documentée, exemples compilables, dépendances NuGet minimales, versionnement SemVer. |
| NFR-10 | Aucun identifiant d'installation transmis à un service de télémétrie ; GitHub reçoit les requêtes nécessaires et les métadonnées HTTP usuelles. |

Délais proposés à valider sur cas réels : requête de métadonnées 15 s, handshake auxiliaire 15 s, fermeture coopérative 30 s, validation du démarrage 60 s ; téléchargement borné par timeout d'inactivité et durée totale plus élevée (proposition : 30 s et 30 min). Ces valeurs sont des paramètres par défaut, pas des SLA. Les limites doivent être testables et les timeouts ne doivent jamais contourner le contrôle des processus.

## 16. Stratégie de tests et critères d'acceptation

### 16.1 Tests unitaires et simulés

- Versions : `1.9.0` / `1.10.0`, égalité, downgrade, préfixes `v`, metadata de build, préversions, tags invalides, version locale invalide.
- Sélection : asset absent, homonymie, architecture, digest absent/malformé, release draft/prerelease, taille nulle/excessive.
- Réseau : `200`, `304` avec/sans cache, `404`, `403`, `429`, `5xx`, TLS refusé, redirections interdites, délai, annulation, JSON corrompu ou surdimensionné.
- Politique : lancement initial, intervalles, changement d'heure, backoff, quota partagé, skip, report, mode désactivé et contrôle manuel, contrôles concurrents.
- Cryptographie : digest valide/invalide, altération d'un octet, signature valide, mauvaise clé, mauvais produit/RID/version/nom, payload modifié, enveloppe non conforme, absence de signature requise. Utiliser des clés de test uniquement.
- Transaction : transitions autorisées/interdites, rejouabilité, journal invalide, chemins hors racine, identités incohérentes, simulation d'erreurs à chaque frontière critique.

### 16.2 Tests d'intégration Windows

Publier deux versions du sample avec SDK réel, mode self-contained single-file. Tester le véritable processus auxiliaire, et non uniquement un mock. Utiliser un serveur HTTP de test injecté au niveau du transport avec fixture locale ; le produit distribué garde ses restrictions d'URL et TLS. Un smoke test séparé vérifie une véritable release GitHub publique sans effectuer d'installation sur une machine de production.

| ID | Scénario | Critère de réussite |
| --- | --- | --- |
| AC-01 | Démarrage sans Internet | L'application reste utilisable ; aucune exception UI non gérée. |
| AC-02 | Release stable plus récente | Versions, notes et asset exacts présentés ; aucun téléchargement avant consentement. |
| AC-03 | Version égale, antérieure ou prerelease | Aucune installation proposée. |
| AC-04 | Préférences et intervalle | Aucune requête automatique avant échéance, choix persistés ; commande manuelle disponible selon politique. |
| AC-05 | Téléchargement annulé ou interrompu | EXE initial identique octet pour octet ; aucun auxiliaire de remplacement actif. |
| AC-06 | Digest/identité/signature invalide | Refus ferme, aucune exécution du fichier reçu, diagnostic exploitable. |
| AC-07 | EXE renommé, chemin avec espaces et Unicode | Le nouveau binaire est installé au chemin local exact ; pas de fichier au nom distant imposé. |
| AC-08 | Mise à jour nominale | Copie auxiliaire, sortie coopérative, remplacement, relance et validation réels ; version N+1 active. |
| AC-09 | Validation absente ou crash immédiat | Ancien binaire restauré si processus arrêté et backup valide ; pas de boucle de relance. |
| AC-10 | Hôte refuse fermeture / travail non sauvegardé | Aucun remplacement, hôte toujours actif. |
| AC-11 | Instance concurrente ou verrou externe | Attente bornée ou abandon ; aucun processus tiers tué. |
| AC-12 | Répertoire non accessible en écriture | Pas d'UAC ni modification ; offre de procédure manuelle. |
| AC-13 | Arrêt forcé de l'auxiliaire à chaque transition | Récupération conforme aux états constatés ; jamais de suppression du seul backup valide. |
| AC-14 | Disque plein / erreur File.Replace | État inspecté, original préservé ou récupération explicite ; pas de succès mensonger. |
| AC-15 | Journal falsifié, chemin de substitution, lien non supporté | Refus des opérations hors périmètre et conservation des preuves nécessaires. |
| AC-16 | Démarrage lent ou nouvelle version encore active après timeout | Aucun rollback destructif ni kill forcé ; diagnostic et récupération après fermeture. |
| AC-17 | Installation WPF et CLI | Core fonctionne indépendamment de WPF ; l'UI WPF ne bloque pas son Dispatcher. |
| AC-18 | Mode auxiliaire avec mutex single-instance de l'hôte | L'auxiliaire démarre sans initialiser WPF ni déclencher la logique normale single-instance. |
| AC-19 | Nettoyage après commit/rollback | Aucun auxiliaire permanent ; nettoyage différé des EXE verrouillés ; sauvegarde conservée si état incertain. |
| AC-20 | Changement d'architecture ou binaire PE incohérent | Refus avant remplacement. |
| AC-21 | Mise à jour d'un client ancien vers une version récente compatible | Handshake et schéma de transaction compris par les deux versions. |
| AC-22 | Installation automatique non sûre pour les données métier | L'hôte peut refuser l'application de la mise à jour et orienter vers une procédure manuelle. |

Tester au minimum sur Windows 11 x64 et ARM64, avec de vrais exécutables de chaque architecture. Windows 10 n'est supporté que si la version de Windows et le runtime cible sont officiellement compatibles et si des tests réels le confirment. L'absence de matériel ou de CI ARM64 impose de déclarer cette architecture non validée ; ne pas annoncer un support non démontré.

Les tests par arrêt forcé du processus ne simulent pas à eux seuls une perte électrique et ne permettent pas de revendiquer une garantie de durabilité absolue.

## 17. Plan incrémental de réalisation — SAW 3.2

Ce plan découpe le travail en lots vérifiables. Chaque lot doit être spécifié selon SAW 3.2, posséder ses gates, consigner ses findings et mettre à jour le ledger. Les conventions exactes de fichiers et commandes proviennent de la version SAW en vigueur, non d'une réinterprétation de Pro-Spec.

| Lot | Objectif | Gate de sortie minimale |
| --- | --- | --- |
| 01 — Cadrage et faisabilité | Bootstrap SAW, choix de licence/TFM, vérification API GitHub, audit des conventions de 2 ou 3 applications cibles, spike de copie et remplacement d'un EXE WPF. | Contrats confirmés ; preuve réelle de relance d'un single-file ; décisions et limites consignées. |
| 02 — Détection | Client GitHub, DTOs, versions, sélection asset, résultats typés. | Tests unitaires verts et lecture d'une release publique réelle. |
| 03 — Politique | État local, horloge, cache, ETag, backoff, skip et report. | Tests déterministes, aucune requête prématurée. |
| 04 — Préparation sécurisée | Téléchargement, progression, annulation, staging, hash et PE. | Rejet des fichiers incomplets ou incorrects ; original inchangé. |
| 05 — Confiance éditeur | Enveloppe signée, clés épinglées, outil/procédure de signature. | Tests positifs/négatifs et release de démonstration signée. |
| 06 — Bootstrap et remplacement | Mode auxiliaire, coordination des processus, IPC, journal, File.Replace, relance. | Test nominal de bout en bout sur un EXE WPF renommé ; test CLI. |
| 07 — Validation et récupération | Signal de disponibilité, commit, rollback, reprise et nettoyage. | Scénarios de panne et interruption démontrés ; aucune boucle automatique. |
| 08 — Intégration WPF | Dialogues, MVVM, progression, préférences, FR/EN, personnalisation. | Sample utilisable ; tests UI et vérification non bloquante. |
| 09 — Industrialisation | Matrice Windows/RID, sécurité, tests CI, packaging NuGet, docs. | Critères AC validés sur plateformes annoncées ; packages testés depuis un projet consommateur. |
| 10 — Pilote réel | Intégration dans une application existante, publication de versions N et N+1, tests de bout en bout. | Mise à jour réelle depuis GitHub et rollback de test ; retour d'expérience, API finale figée. |

Les lots 01 à 05 ne doivent pas conduire à publier un updater présenté comme complet. Le lot 06 dépend du résultat du spike : si la copie de l'EXE actuel ne convient pas à certaines applications, consigner le problème et arbitrer avant tout changement d'architecture. L'option de secours possible est un petit auxiliaire embarqué extrait temporairement, mais elle n'est pas le design nominal approuvé par cette spécification.

La publication V1.0 n'intervient qu'après clôture des lots, validation des gates et traitement explicite des findings bloquants.

## 18. Livrables attendus pour la V1.0

- Code source Core et WPF, licence validée, README d'intégration rapide.
- Packages NuGet `OD.GitHubUpdater.Core` et `OD.GitHubUpdater.Wpf` (noms à réserver/vérifier avant publication).
- Samples WPF et CLI autonomes et scripts de build/release reproductibles.
- Tests unitaires et tests d'intégration Windows, incluant la matrice des critères d'acceptation.
- Guide intégrateur : bootstrap, configuration, cycle de vie, politique de confiance, exemples de versions et d'assets.
- Guide publication : conventions GitHub, signature indépendante et protection/rotation des clés, vérification d'une release avant diffusion.
- Guide utilisateur et récupération : diagnostic, emplacement des fichiers, restauration manuelle, limites du rollback et absence de support des répertoires protégés.
- Documentation des versions du protocole et du journal ; règles de compatibilité interversions.
- Bilan de la première intégration réelle et liste des limitations connues.

## 19. Arbitrages et décisions à valider avant implémentation

Les décisions suivantes précisent les points qui n'avaient pas été explicitement tranchés dans la discussion initiale. Elles sont proposées comme baseline de V1, et ne constituent pas une validation déjà donnée par le porteur du projet.

| ID | Décision proposée | Justification |
| --- | --- | --- |
| D-01 | Nom OD.GitHubUpdater ; .NET 10 ; licence MIT sous réserve de confirmation. | Cohérence avec l'écosystème des applications cibles. |
| D-02 | NTFS local uniquement pour le remplacement automatique ; x64/ARM64 après validation réelle. | Réduction du périmètre des comportements de fichiers et de sécurité non maîtrisés. |
| D-03 | Fréquence hebdomadaire par défaut ; mensuelle et manuelle configurables. | Compromis entre fréquence des releases, gêne utilisateur et quotas. |
| D-04 | Canal stable, endpoint `latest`, pas de fallback vers l'historique. | Respect du choix de publication et simplification du contrat. |
| D-05 | SemVer strict à trois composantes ; asset exact configuré. | Éviter les installations ambiguës et rétrogradations. |
| D-06 | Digest SHA-256 obligatoire ; signature indépendante supportée en V1 et recommandée. | Protection de base sans rendre le mécanisme de release existant inutilisable ; mode signé pour une meilleure authenticité. |
| D-07 | Signature ECDSA P-256 sur un payload liant identité, version, RID, taille et hash ; asset compagnon `.sig.json`. | Éviter la substitution d'un binaire légitime provenant d'un autre produit ou canal. |
| D-08 | Pas d'UAC ni d'arrêt forcé ; fermeture coopérative et procédure manuelle en cas de blocage. | Préserver le travail utilisateur et éviter d'élever inutilement les privilèges. |
| D-09 | Rollback binaire et protocole de démarrage validé obligatoires pour la V1 ; données métier sous responsabilité de l'hôte. | Éviter une promesse de fiabilité que le simple remplacement d'EXE ne peut tenir. |
| D-10 | FR/EN et package WPF optionnel, CommunityToolkit.Mvvm. | Réutilisation immédiate dans les applications existantes sans couplage graphique du Core. |
| D-11 | OD.EditMediaInfo comme premier pilote proposé. | Application représentative de la distribution single-file ; à confirmer après audit de ses releases et de son cycle de vie. |

Les paramètres numériques (timeouts, quotas locaux, taille maximale, rétention) constituent des valeurs de départ ajustables après tests. Les contrats de sécurité, de consentement et de préservation des données ne peuvent pas être assouplis sans décision documentée.

## 20. Évolutions hors V1 envisageables

- Canal prerelease explicite ; recherche du maximum SemVer dans un historique paginé.
- Authenticode avec vérification de l'éditeur épinglé, selon la politique de publication.
- Support d'autres plateformes et d'autres fournisseurs de releases uniquement si un besoin réel le justifie.
- Distribution ZIP ou multifichier, impliquant un autre modèle de transaction.
- Historique utilisateur de mises à jour et restauration volontaire d'une version précédente.

Ces points ne sont pas des engagements de roadmap. Ne pas introduire d'abstractions complexes uniquement pour les anticiper.

## 21. Références techniques

- GitHub REST API — Releases : https://docs.github.com/en/rest/releases/releases
- GitHub REST API — Release assets (dont le champ `digest`) : https://docs.github.com/en/rest/releases/assets
- GitHub REST API — Rate limits : https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api
- GitHub REST API — API versions : https://docs.github.com/en/rest/about-the-rest-api/api-versions
- Microsoft Learn — Single-file deployment : https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview
- Microsoft Learn — File.Replace : https://learn.microsoft.com/en-us/dotnet/api/system.io.file.replace
- Microsoft Learn — Environment.ProcessPath : https://learn.microsoft.com/en-us/dotnet/api/system.environment.processpath
- Semantic Versioning 2.0.0 : https://semver.org/
- NuGet versioning : https://learn.microsoft.com/en-us/nuget/concepts/package-versioning
- CommunityToolkit.Mvvm : https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/

## 22. Conclusion

OD.GitHubUpdater n'est ni un installateur ni un gestionnaire générique de déploiement. Sa responsabilité est d'ajouter aux applications Windows single-file une mise à jour fiable et consentie, à partir de releases GitHub publiques, sans infrastructure additionnelle.

La difficulté principale est la cohérence du remplacement local et de la récupération, et non l'accès à GitHub. La simplicité de l'intégration devra être obtenue par mutualisation des mécanismes complexes, jamais par omission des contrôles de sécurité ou des scénarios de panne.
