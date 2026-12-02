# GestionCommande ERP

ERP de gestion commerciale et opérationnelle — Windows Forms, .NET Framework 4.7.2,
SQL Server, Entity Framework 6 (Database First).

## Mise en route (membres de l'équipe)

1. Exécuter, dans l'ordre, les scripts de `Database/` sur votre base `GestionCommande`
   (tous idempotents, uniquement des ajouts, sans perte de données) :
   0. `00_Schema_Initial.sql` (crée la base et les tables de départ si elles n'existent pas)
   1. `01_Evolution_Stock_Facturation.sql`
   2. `02_Evolution_ERP.sql`
   3. `03_Demande_Annulation.sql`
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
| RESPONSABLE_LOGISTIQUE | Planification des livraisons, affectation des livreurs, retours |
| LIVREUR | Ses livraisons uniquement : démarrer, confirmer, signaler un échec (commentaire) |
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
| `LivraisonController` | Planification, livreur, échec, retour, historique |
| `FactureController` | Facture depuis une commande, paiements clients, statut de paiement |
| `FournisseurController`, `AchatController` | Fournisseurs, réceptions (entrée de stock), paiements et avances, soldes |
| `StatistiquesController` | Indicateurs et données des graphiques |
| `ParametresApplication.cs` | Société et timbre fiscal lus dans `App.config` (en-tête des factures) |
| `Securite/` | `MotDePasse` (PBKDF2), `Session` (utilisateur connecté), `Autorisation` (matrice rôle → permissions) |
| `Workflow/WorkflowCommande.cs` | Transitions de statut autorisées et historique |
| `Internal/` | `ContexteExtensions` (enregistrement + traduction des erreurs SQL), `StockOperations` (mise à jour atomique du stock), `Verification` (contrôles de saisie) |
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
| `Forms/Logistique` | Planification des livraisons, « Mes livraisons » du livreur |
| `Forms/Facturation` | Factures, impression, comptabilité (paiements) |
| `Forms/Achats` | Fournisseurs (fiche financière), réceptions |
| `Forms/Admin` | Utilisateurs, seuils |
| `Forms/Client` | Espace client |
| `Forms/Analytics` | Tableau de bord (graphiques) |

**Views** — `SelectionClientForm`, `SelectionArticleForm` : dialogues de recherche réutilisés par les écrans de commande.

**Database** — `01_…` puis `02_…` : scripts de migration idempotents.

## Mettre à jour le modèle EF après une évolution de la base

Dans Visual Studio : `DataAccess/GestionCommandeModel.edmx` > *Mettre à jour le modèle à partir de
la base de données*, puis *Exécuter l'outil personnalisé* sur `DataAccess/GestionCommandeModel.Context.tt`
et `Models/GestionCommandeModel.tt`. Ne pas modifier les fichiers générés : utiliser `Models/Partials`.
