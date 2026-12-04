# GestionCommande ERP

ERP de gestion commerciale et opérationnelle — Windows Forms, .NET Framework 4.7.2,
SQL Server, Entity Framework 6 (Database First).

> Présentation du projet (titre, architecture, suivi) : **[PRESENTATION_PROJET.md](PRESENTATION_PROJET.md)** ·
> besoins fonctionnels de chaque rôle : **[BESOINS_FONCTIONNELS.md](BESOINS_FONCTIONNELS.md)**.
>
> Comprendre le code : **[ARCHITECTURE.md](ARCHITECTURE.md)** (couches, modules, rôle de chaque
> fichier) · **[ROLES.md](ROLES.md)** (chaque rôle : actions, fichiers, code, liens entre rôles) ·
> **[Database/RELATIONS.md](Database/RELATIONS.md)** (tables, relations, diagramme de classes) ·
> **[DIAGRAMME_CLASSES.md](DIAGRAMME_CLASSES.md)** (relations entre toutes les classes : modèle
> métier et architecture applicative).

## Mise en route (membres de l'équipe)

1. Exécuter, dans l'ordre, les scripts de `Database/` sur votre base `GestionCommande`
   (tous idempotents, uniquement des ajouts, sans perte de données) :
   0. `00_Schema_Initial.sql` (crée la base et les tables de départ si elles n'existent pas)
   1. `01_Evolution_Stock_Facturation.sql`
   2. `02_Evolution_ERP.sql`
   3. `03_Demande_Annulation.sql` (demandes d'annulation clients)
   4. `03_Bon_Livraison.sql` (bons de livraison clients)
2. Adapter `data source` dans `GestionCommande/App.config` (chaîne `GestionCommandeEntities`).
3. Lancer l'application et se connecter avec le compte administrateur initial :
   **admin@erp.local / Admin@2026** (changement de mot de passe obligatoire à la 1re connexion).
4. Dans **Administration > Utilisateurs**, créer les comptes internes (mot de passe provisoire).

## Rôles

| Rôle | Principales actions |
|---|---|
| ADMIN | Comptes et rôles, seuils de validation, statistiques, fournisseurs, prix de vente, validation des commandes créées par un commercial |
| COMMERCIAL | Clients, création / modification des commandes, validation ou refus (motif) des commandes des autres, statistiques |
| RESPONSABLE_STOCK | Produits (hors prix), stock et inventaires, fournisseurs, réceptions de marchandise, préparation des commandes |
| RESPONSABLE_LOGISTIQUE | Planification des livraisons, affectation des livreurs, retours, bons de livraison |
| LIVREUR | Ses livraisons uniquement : bon de livraison, démarrer, confirmer (réceptionnaire), signaler un échec (commentaire) |
| COMPTABLE | Factures, paiements clients, paiements et avances fournisseurs, soldes fournisseurs |
| CLIENT | Inscription publique ; voit uniquement ses commandes, livraisons et factures |

Les droits sont définis à un seul endroit (`Controllers/Securite/Autorisation.cs`) et vérifiés
dans chaque méthode métier (pas seulement en masquant les boutons).

## Workflow d'une commande

```
Création ─ contrôle automatique ─┬─ normal ────────────────► VALIDEE ─► EN_PREPARATION ─► PRETE ─► EN_COURS_LIVRAISON ─► LIVREE
                                 └─ exceptionnel ─► EN_ATTENTE_VALIDATION ─┬─ validée ─┘                    │ échec : retour à PRETE
                                                                            └─ REFUSEE (motif)               │ retour : ANNULEE + stock réintégré
EN_ATTENTE_VALIDATION / VALIDEE ─► ANNULEE (commercial ou client propriétaire, si non facturée)
```

- **Exceptionnelle** si montant HT > seuil (5 000 DT par défaut), remise > seuil (10 %) ou stock
  insuffisant. Seuils dans la table `ParametreValidation`, modifiables par l'ADMIN.
- **Commande passée ou modifiée par un CLIENT** : toujours EN_ATTENTE_VALIDATION, quel que soit le
  contrôle automatique ; un commercial la valide ou la refuse. Si le client modifie une commande
  déjà validée (pas encore en préparation), elle repasse en attente et son stock est réintégré.
- **Annulation par le client** selon le statut (jamais si la commande est facturée : avoir) :

  | Statut | Client | Suite |
  |---|---|---|
  | EN_ATTENTE_VALIDATION, VALIDEE | Annulation directe | Stock réintégré si validée |
  | EN_PREPARATION, PRETE | **Demande** d'annulation (motif obligatoire) | Préparation et livraison suspendues ; le COMMERCIAL accepte ou refuse (motif) ; si acceptée, le RESPONSABLE_STOCK confirme la remise en rayon → stock réintégré, ANNULEE |
  | EN_COURS_LIVRAISON | Refusée | Refus du colis auprès du livreur → échec puis retour (logistique) |
  | LIVREE | Refusée | Retour de marchandise (service commercial) |
- **Stock retiré au passage à VALIDEE**, de façon atomique (pas de survente, pas de double sortie) ;
  réintégré en cas d'annulation ou de retour.
- Transitions centralisées dans `Controllers/Workflow/WorkflowCommande.cs` ; chaque changement est
  historisé (qui, quand, ancien / nouveau statut, motif).
- Facture possible dès VALIDEE ; une commande facturée n'est plus modifiable ni annulable.

## Bons de livraison

- **Émis automatiquement** quand la logistique planifie une livraison (même transaction) :
  numéro `BL-AAAA-NNNNN` généré par SQL Server, copie figée du client, de l'adresse et des articles.
- Le livreur le consulte et l'imprime (PDF) avant le départ. À la livraison, il saisit le **nom
  du réceptionnaire** qui a signé le bon (mode `SIGNATURE`) ; ou le client confirme lui-même la
  réception depuis son espace (mode `ELECTRONIQUE`). Réception complète uniquement.
- Échec de livraison : le bon passe `NON_LIVRE` ; la replanification émet un nouveau bon.
- Consultation (lecture seule) : ADMIN, COMMERCIAL, RESPONSABLE_STOCK, RESPONSABLE_LOGISTIQUE,
  COMPTABLE ; le livreur ne voit que ses bons, le client que ceux de ses commandes.
- Logo facultatif : clé `Societe.Logo` dans `GestionCommande/App.config`.

## Approvisionnement et fournisseurs

Réception (RESPONSABLE_STOCK) : fournisseur actif + n° de bon + lignes (produit, quantité, prix
d'achat) → entrées de stock dans la même transaction. Paiements (COMPTABLE) : réglement d'un achat
(≤ reste à payer) ou avance. Solde fournisseur = achats − paiements, calculé, jamais stocké.
Montants non modifiables : annulation avec motif (visible, exclue des calculs).

## Architecture

```
GestionCommande (écrans WinForms) ─┬─> Controllers (règles métier, droits, workflow) ──> DataAccess (EF6) ──> SQL Server
Views (dialogues de sélection) ────┘          │                                              │
                                              └──────────────── Models (entités, DTO) ◄──────┘
```

Règle : **un écran n'accède jamais à la base**. Il appelle un contrôleur, qui vérifie les droits
(`Autorisation.Exiger`), applique les règles, enregistre, et lève une exception de
`Controllers/Exceptions` si quelque chose est refusé. L'écran affiche l'erreur avec `Ui.Erreur`.

### Exceptions (`Controllers/Exceptions/`)

Toutes héritent de `BusinessException` : leur message est destiné à l'utilisateur.

| Exception | Quand |
|---|---|
| `BusinessException` | Base : toute règle de gestion non respectée |
| `AccesRefuseException` | Non connecté, rôle sans la permission, ou action hors de son périmètre |
| `DonneeInvalideException` | Champ obligatoire, longueur, format d'email, valeur hors limites |
| `DoublonException` | Email, bon de livraison… déjà utilisé (contrôle ou index unique SQL) |
| `EntiteIntrouvableException` | Commande, facture, fournisseur… inexistant ou supprimé |
| `StockInsuffisantException` | Validation de commande ou sortie de stock sans stock suffisant |
| `TransitionInvalideException` | Changement de statut refusé par le workflow |

Affichage centralisé : `Ui.Erreur` (accès refusé, avertissement métier ou erreur technique), et
`Program.cs` intercepte toute exception non prévue au lieu de fermer l'application.

### Rôle de chaque fichier

**Models** — données (aucune logique d'accès)

| Fichier | Rôle |
|---|---|
| `GestionCommandeModel.tt` (+ `.cs`) | Modèle T4 qui génère une classe par table — **ne pas modifier les classes générées** |
| `Article.cs`, `Client.cs`, `Commande.cs`, … `Utilisateur.cs` | Entités générées (une par table SQL) |
| `Partials/*.Partial.cs` | Propriétés calculées ajoutées aux entités (nom complet, total, sous le seuil…), jamais écrasées |
| `Dto/*.cs` | Objets de lecture pour les listes et tableaux de bord (CommandeResume, FactureResume, synthèses…) |
| `StatutCommande.cs` | Constantes : statuts de commande / livraison / paiement, modes de paiement, codes rôle et leurs libellés |

**DataAccess** — accès SQL Server

| Fichier | Rôle |
|---|---|
| `GestionCommandeModel.edmx` (+ `.Designer.cs`) | Modèle EF6 Database First (schéma ↔ classes) |
| `GestionCommandeModel.Context.tt` / `.cs` | Génère `GestionCommandeEntities` (le DbContext) |
| `ContexteFactory.cs` | Crée un contexte configuré (sans chargement paresseux) |
| `App.config` | Chaîne de connexion utilisée par le concepteur EDMX de Visual Studio |

**Controllers** — logique métier (un contrôleur par domaine)

| Fichier | Rôle |
|---|---|
| `AuthController` | Connexion, déconnexion, inscription client, changement de mot de passe |
| `UtilisateurController` | Comptes internes : création, rôle, activation, réinitialisation (ADMIN) |
| `ParametreController` | Seuils de validation (montant, remise) |
| `ClientController`, `CategorieController`, `ArticleController` | Référentiels |
| `CommandeController` | Création avec contrôle automatique, validation / refus, préparation, modification, annulation |
| `StockController` | Entrées, sorties, inventaire, historique des mouvements |
| `LivraisonController` | Planification (+ émission du bon), livreur, réception, échec, retour, historique |
| `BonLivraisonController` | Bons de livraison : consultation filtrée par rôle, recherche, émission manuelle, confirmation électronique du client |
| `FactureController` | Facture depuis une commande, paiements clients, statut de paiement |
| `FournisseurController`, `AchatController` | Fournisseurs, réceptions (entrée de stock), paiements et avances, soldes |
| `StatistiquesController` | Indicateurs et données des graphiques |
| `ParametresApplication.cs` | Société et timbre fiscal lus dans `App.config` (en-tête des factures) |
| `Securite/` | `MotDePasse` (PBKDF2), `Session` (utilisateur connecté), `Autorisation` (matrice rôle → permissions) |
| `Workflow/WorkflowCommande.cs` | Transitions de statut autorisées et historique |
| `Internal/` | `ContexteExtensions` (enregistrement + traduction des erreurs SQL), `StockOperations` (mise à jour atomique du stock), `BonLivraisonOperations` (émission, réception, clôture des bons), `Verification` (contrôles de saisie) |
| `Exceptions/` | Voir ci-dessus |

**GestionCommande** — application WinForms

| Dossier / fichier | Rôle |
|---|---|
| `Program.cs` | Démarrage : connexion → changement de mot de passe si nécessaire → fenêtre principale |
| `Forms/Auth` | Connexion / inscription, changement de mot de passe |
| `Forms/Shell` | Fenêtre principale (barre latérale selon le rôle), accueil par rôle, profil |
| `Forms/Commun` | `Theme` (couleurs, styles), `Composants` (cartes, barres d'actions, dialogues), `Ui` (messages, grilles, formats) |
| `Forms/Commandes` | Liste, détail / historique, modification, validation des commandes |
| `CommandeForm.cs` | Saisie d'une nouvelle commande |
| `GestionClientForm.cs`, `GestionArticleForm.cs` | Clients, produits |
| `Forms/Stock` | Stock, historique des mouvements, préparation des commandes |
| `Forms/Logistique` | Planification des livraisons, « Mes livraisons » du livreur, bons de livraison (liste, détail, impression PDF) |
| `Forms/Facturation` | Factures, impression, comptabilité (paiements) |
| `Forms/Achats` | Fournisseurs (fiche financière), réceptions |
| `Forms/Admin` | Utilisateurs, seuils |
| `Forms/Client` | Espace client |
| `Forms/Analytics` | Tableau de bord (graphiques) |

**Views** — `SelectionClientForm`, `SelectionArticleForm` : dialogues de recherche réutilisés par les écrans de commande.

**Database** — `01_…`, `02_…` puis `03_…` : scripts de migration idempotents.
[`Database/RELATIONS.md`](Database/RELATIONS.md) : tables, relations, cardinalités et diagramme de classes.

## Mettre à jour le modèle EF après une évolution de la base

Dans Visual Studio : `DataAccess/GestionCommandeModel.edmx` > *Mettre à jour le modèle à partir de
la base de données*, puis *Exécuter l'outil personnalisé* sur `DataAccess/GestionCommandeModel.Context.tt`
et `Models/GestionCommandeModel.tt`. Ne pas modifier les fichiers générés : utiliser `Models/Partials`.
