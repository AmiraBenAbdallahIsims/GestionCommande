# Architecture de GestionCommande ERP

Ce document explique **comment l'application est construite** : les projets et leurs
dépendances, le chemin d'une action de l'écran jusqu'à la base, puis **chaque module de gestion**
avec ses fichiers, leur rôle, leur contenu et les liens entre eux.

- Pour **installer** l'application : voir [README.md](README.md).
- Pour les **tables et leurs relations** (diagramme de classes) : voir
  [Database/RELATIONS.md](Database/RELATIONS.md).

---

## 1. Vue d'ensemble

### 1.1 Les 5 projets de la solution

| Projet | Type | Rôle en une phrase |
|---|---|---|
| **Models** | Bibliothèque | Les **données** : une classe par table, plus des objets de lecture (DTO) et des constantes. Aucune logique. |
| **DataAccess** | Bibliothèque | L'**accès à SQL Server** avec Entity Framework 6 (modèle EDMX + DbContext). |
| **Controllers** | Bibliothèque | La **logique métier** : règles de gestion, droits par rôle, workflow, transactions. |
| **Views** | Bibliothèque WinForms | Deux **fenêtres de recherche** réutilisables (choisir un client, choisir un produit). |
| **GestionCommande** | Application WinForms (.exe) | Les **écrans** : connexion, fenêtre principale, un écran par fonctionnalité. |

### 1.2 Qui dépend de qui

```mermaid
flowchart LR
    GC["GestionCommande<br/>(écrans, .exe)"] --> V["Views<br/>(sélection)"]
    GC --> C["Controllers<br/>(métier)"]
    GC --> M["Models<br/>(entités, DTO)"]
    V --> C
    V --> M
    C --> DA["DataAccess<br/>(EF6)"]
    C --> M
    DA --> M
    DA --> DB[("SQL Server<br/>GestionCommande")]
```

La flèche se lit « utilise ». **Règle d'or** : un écran n'accède **jamais** directement à la base.
Il passe toujours par un contrôleur.

### 1.3 Les couches et leurs responsabilités

```
┌──────────────────────────────────────────────────────────────────────────┐
│ PRÉSENTATION  GestionCommande + Views                                    │
│   Afficher, saisir, appeler un contrôleur, afficher le résultat/l'erreur │
├──────────────────────────────────────────────────────────────────────────┤
│ MÉTIER        Controllers                                                │
│   1. Vérifier les droits (Autorisation.Exiger)                           │
│   2. Valider la saisie (Verification)                                    │
│   3. Appliquer les règles (workflow, seuils, stock…)                     │
│   4. Enregistrer dans une transaction                                    │
│   5. En cas de refus : lever une exception de Controllers/Exceptions     │
├──────────────────────────────────────────────────────────────────────────┤
│ ACCÈS AUX DONNÉES  DataAccess                                            │
│   GestionCommandeEntities (DbContext EF6), créé par ContexteFactory      │
├──────────────────────────────────────────────────────────────────────────┤
│ DONNÉES       Models (classes)  ↔  SQL Server (tables)                   │
└──────────────────────────────────────────────────────────────────────────┘
```

---

## 2. Le chemin d'une action, de bout en bout

Exemple : **un commercial valide une commande en attente**.

```mermaid
sequenceDiagram
    actor U as Commercial
    participant F as ValidationCommandesForm
    participant C as CommandeController
    participant A as Autorisation
    participant W as WorkflowCommande
    participant S as StockOperations
    participant E as GestionCommandeEntities
    participant DB as SQL Server

    U->>F: clic « Valider »
    F->>C: Valider(numeroCommande)
    C->>A: Exiger(CommandesValider)
    A-->>C: ok (sinon AccesRefuseException)
    C->>C: VerifierDroitDecision (pas sa propre commande)
    C->>E: charger la commande + lignes
    C->>S: MouvementCommande (retrait du stock, UPDATE atomique)
    S-->>C: stock insuffisant ? → StockInsuffisantException
    C->>W: ChangerStatut(EN_ATTENTE → VALIDEE)
    W->>W: transition autorisée ? + historique
    C->>E: Sauvegarder() (une transaction)
    E->>DB: INSERT / UPDATE
    C-->>F: fin normale
    F-->>U: « Commande validée »
    Note over F: en cas d'exception : Ui.Erreur(...) affiche le message
```

Tous les modules suivent ce même schéma : **Écran → Contrôleur → (Autorisation, Workflow,
StockOperations, Verification) → DbContext → SQL Server**.

---

## 3. Démarrage et navigation

```mermaid
flowchart LR
    P[Program.cs] --> A[AccueilForm<br/>connexion / inscription]
    A -->|mot de passe provisoire| CM[ChangerMotDePasseForm]
    A --> S[ShellForm<br/>fenêtre principale]
    CM --> S
    S -->|clic menu| PG[Page incorporée<br/>ex. ListeCommandesForm]
    S -->|Déconnexion| A
```

| Fichier | Rôle | Contenu |
|---|---|---|
| `GestionCommande/Program.cs` | Point d'entrée de l'application | Boucle connexion → changement de mot de passe éventuel → fenêtre principale ; retour à la connexion après déconnexion. Gestionnaire global des exceptions non prévues (`Application.ThreadException` → `Ui.Erreur`). |
| `GestionCommande/App.config` | Configuration | Chaîne de connexion `GestionCommandeEntities`, infos société et timbre fiscal (lus par `ParametresApplication`). |
| `Forms/Shell/ShellForm.cs` | Fenêtre principale | Barre latérale (`EntreesMenu()` : une entrée par écran, avec la permission requise ; seules les entrées autorisées pour le rôle s'affichent), en-tête (nom, rôle, profil, déconnexion), `OuvrirPage()` qui incorpore l'écran choisi. Classe interne `EntreeMenu`. |
| `Forms/Shell/TableauRoleForm.cs` | Accueil propre à chaque rôle | Indicateurs (cartes KPI) et liste de travail du rôle : commandes à valider (commercial), à préparer (stock), à planifier (logistique), mes livraisons (livreur), à facturer (comptable), espace client (client). Utilise plusieurs contrôleurs. |
| `Forms/Shell/ProfilForm.cs` | Profil de l'utilisateur connecté | Nom, email, rôle ; bouton qui ouvre `ChangerMotDePasseForm`. |

**Menu de la barre latérale → écran → permission requise :**

| Section | Entrée | Écran | Permission |
|---|---|---|---|
| — | Accueil | `TableauRoleForm` | (tous) |
| VENTES | Commandes | `ListeCommandesForm` | CommandesConsulter |
| VENTES | Nouvelle commande | `CommandeForm` | CommandesCreer |
| VENTES | Commandes à valider | `ValidationCommandesForm` | CommandesValider |
| VENTES | Clients | `GestionClientForm` | ClientsConsulter |
| STOCK | Produits | `GestionArticleForm` | ProduitsConsulter |
| STOCK | État du stock | `GestionStockForm` | StockConsulter |
| STOCK | Mouvements de stock | `HistoriqueStockForm` | StockConsulter |
| STOCK | Préparation | `PreparationForm` | CommandesPreparer |
| ACHATS | Fournisseurs | `FournisseursForm` | FournisseursConsulter / FinanceFournisseurConsulter |
| ACHATS | Réceptions | `AchatsForm` | AchatsConsulter |
| LOGISTIQUE | Livraisons | `LivraisonsForm` | LivraisonsConsulter |
| LOGISTIQUE | Mes livraisons | `MesLivraisonsForm` | LivraisonsEffectuer |
| FINANCE | À facturer / impayés | `ComptabiliteForm` | FacturesGerer |
| FINANCE | Factures | `ListeFacturesForm` | FacturesConsulter |
| PILOTAGE | Tableau de bord | `TableauDeBordForm` | StatistiquesConsulter |
| ADMINISTRATION | Utilisateurs | `UtilisateursForm` | UtilisateursGerer |
| ADMINISTRATION | Seuils de validation | `ParametresForm` | ParametresGerer |

---

## 4. Les briques transversales (utilisées par tous les modules)

### 4.1 Sécurité — `Controllers/Securite/`

| Fichier | Rôle | Contenu |
|---|---|---|
| `MotDePasse.cs` | Hachage des mots de passe | `Hacher()` (PBKDF2-SHA256, sel aléatoire de 16 octets, 100 000 itérations), `Verifier()` (comparaison en temps constant), `Valider()` (8 caractères minimum, au moins une lettre et un chiffre). Le mot de passe n'est **jamais** stocké en clair. |
| `Session.cs` | Utilisateur connecté | `UtilisateurConnecte` (Id, nom, prénom, email, rôle, `CodeClient` pour un client) et `Session` statique (`Utilisateur`, `EstConnecte`, `Fermer()`). Remplie par `AuthController.Connecter`. |
| `Autorisation.cs` | **Droits par rôle (point unique)** | `enum Permission` (ClientsGerer, CommandesValider, StockGerer…), matrice rôle → permissions, et `Peut()` / `Exiger()` / `ExigerUneDe()`. Chaque méthode de contrôleur commence par `Exiger(...)`. Les écrans s'en servent seulement pour masquer les boutons ; la vraie protection est dans le contrôleur. |

### 4.2 Workflow — `Controllers/Workflow/WorkflowCommande.cs`

**Seul endroit** où l'on change le statut d'une commande.

| Élément | Contenu |
|---|---|
| Dictionnaire `Transitions` | Liste des passages autorisés et de la permission exigée pour chacun : EN_ATTENTE_VALIDATION → VALIDEE / REFUSEE / ANNULEE · VALIDEE → EN_PREPARATION / ANNULEE / EN_ATTENTE_VALIDATION · EN_PREPARATION → PRETE · PRETE → EN_COURS_LIVRAISON / ANNULEE · EN_COURS_LIVRAISON → LIVREE / PRETE (échec). |
| `ChangerStatut()` | Vérifie la transition (sinon `TransitionInvalideException`) et le droit, change le statut et ajoute une ligne à `HistoriqueStatutCommande` (qui, quand, ancien / nouveau statut, motif). |
| `TracerCreation()` | Première ligne d'historique à la création. |
| `EstAutorisee()`, `Suivants()` | Pour savoir quelles actions proposer à l'écran. |

### 4.3 Outils internes — `Controllers/Internal/`

| Fichier | Rôle | Contenu |
|---|---|---|
| `ContexteExtensions.cs` | Enregistrement sûr | `ctx.Sauvegarder()` : appelle `SaveChanges()` et traduit les erreurs SQL en messages clairs (doublon → `DoublonException`, contrainte → `BusinessException`, validation → `DonneeInvalideException`). |
| `StockOperations.cs` | Mise à jour du stock sans survente | `AppliquerVariation()` (UPDATE atomique « seulement si le stock reste ≥ 0 »), `DefinirStock()` (inventaire), `Tracer()` (ligne `MouvementStock` avec utilisateur, fournisseur, achat), `MouvementCommande()` (sortie ou réintégration du stock d'une commande). |
| `Verification.cs` | Contrôles de saisie | `Requis()`, `Facultatif()`, `StrictementPositif()` ; longueurs alignées sur les colonnes SQL. |

### 4.4 Exceptions — `Controllers/Exceptions/`

Toutes héritent de `BusinessException` : leur message est écrit pour l'utilisateur.

| Fichier | Levée quand… |
|---|---|
| `BusinessException.cs` | Règle de gestion non respectée (classe de base) |
| `AccesRefuseException.cs` | Non connecté, rôle sans permission, action hors de son périmètre |
| `DonneeInvalideException.cs` | Champ obligatoire, longueur, format d'email… |
| `DoublonException.cs` | Email ou numéro de bon déjà utilisé |
| `EntiteIntrouvableException.cs` | Enregistrement inexistant ou supprimé |
| `StockInsuffisantException.cs` | Pas assez de stock |
| `TransitionInvalideException.cs` | Changement de statut interdit par le workflow |

### 4.5 Configuration — `Controllers/ParametresApplication.cs`

Lit dans `App.config` le nom, l'adresse, le téléphone, l'email et le matricule fiscal de la
société, ainsi que le timbre fiscal (1,000 DT par défaut). Ces valeurs servent à l'en-tête et
au total des factures.

### 4.6 Interface commune — `GestionCommande/Forms/Commun/`

| Fichier | Rôle | Contenu |
|---|---|---|
| `Theme.cs` | Identité visuelle | Palette, polices, `Appliquer()` (restyle un formulaire entier), `BoutonPrimaire` / `Secondaire` / `Danger`, `Grille()` (style des tableaux), couleurs par statut. |
| `Composants.cs` | Briques d'écran | `Incorporer()` (place un écran dans la fenêtre principale), `Kpi()` / `BandeKpi()` (cartes indicateurs), `BarreActions()`, `Bouton()`, `DemanderTexte()` (saisie d'un motif), `EtatVide()` (message dans une grille vide). |
| `Ui.cs` | Utilitaires | `Erreur()` (**affichage centralisé des erreurs** : accès refusé, erreur métier ou panne technique), `Info()`, `Confirmer()`, `CreerGrille()`, `Colonne()`, `Montant()` (format DT), culture française. |

### 4.7 Données — `Models/` et `DataAccess/`

| Fichier / dossier | Rôle | Contenu |
|---|---|---|
| `Models/GestionCommandeModel.tt` | Générateur T4 | Produit une classe C# par table à partir de l'EDMX. **Ne pas modifier les fichiers générés.** |
| `Models/<Table>.cs` (21 fichiers) | Entités | Une propriété par colonne, plus des propriétés de navigation (`Commande.LigneCommandes`, `Facture.Paiements`…). |
| `Models/Partials/*.Partial.cs` | Compléments d'entités | Propriétés calculées qui ne sont jamais écrasées : `Article.NomCategorie`, `NomFournisseur`, `EstSousSeuil` · `Client.NomComplet` · `LigneCommande` (montant) · `Facture` · `MouvementStock` (libellés). |
| `Models/Dto/*.cs` | Objets de lecture | Lignes prêtes à afficher, avec jointures et totaux : `CommandeResume`, `ResultatCommande`, `FactureResume`, `LivraisonResume`, `UtilisateurResume`, `SyntheseFournisseur`, `AchatResume`, `PaiementFournisseurResume`, `DepensePeriode`, `IndicateursCles`, `StatPeriode`, `StatStatut`, `TopArticle`, `TopClient`. |
| `Models/StatutCommande.cs` | Constantes | `StatutCommande`, `OrigineCommande`, `StatutLivraison`, `StatutPaiementFacture`, `StatutPaiementAchat`, `ModePaiement`, `TypeMouvementStock`, `CodesRole`, avec leurs libellés en français. |
| `DataAccess/GestionCommandeModel.edmx` | Modèle EF6 | Correspondance entre les tables et les classes (21 entités). |
| `DataAccess/GestionCommandeModel.Context.tt / .cs` | DbContext | `GestionCommandeEntities` : un `DbSet` par table (`Commandes`, `Articles`…). |
| `DataAccess/ContexteFactory.cs` | Création du contexte | `Creer()` : contexte sans chargement paresseux ni proxy. On charge explicitement avec `Include`. |
| `DataAccess/App.config` | Configuration | Chaîne de connexion utilisée par le concepteur EDMX de Visual Studio. |

---

## 5. Les modules de gestion

Pour chaque module : **qui l'utilise**, la chaîne de fichiers, puis le rôle et le contenu de chaque fichier.

### 5.1 Authentification et comptes

**Utilisateurs :** tout le monde (connexion), visiteur (inscription), ADMIN (comptes et seuils).

```mermaid
flowchart LR
    AF[AccueilForm] --> AC[AuthController]
    CMF[ChangerMotDePasseForm] --> AC
    UF[UtilisateursForm] --> UC[UtilisateurController]
    PF[ParametresForm] --> PC[ParametreController]
    AC --> MDP[MotDePasse] & SES[Session]
    AC & UC --> T1[(Utilisateur, Role, Client)]
    PC --> T2[(ParametreValidation)]
```

| Fichier | Rôle | Contenu |
|---|---|---|
| `Forms/Auth/AccueilForm.cs` | Connexion et inscription | Deux panneaux : connexion (email, mot de passe, afficher / masquer) et inscription publique (nom, prénom, email, mot de passe, confirmation). |
| `Forms/Auth/ChangerMotDePasseForm.cs` | Changement de mot de passe | Obligatoire après un mot de passe provisoire ; accessible aussi depuis le profil. |
| `Forms/Admin/UtilisateursForm.cs` | Gestion des comptes (ADMIN) | Liste des comptes ; création d'un compte interne (`CompteInterneDialog`, mot de passe provisoire généré et copié dans le presse-papiers) ; changement de rôle ; activation / désactivation ; réinitialisation du mot de passe. |
| `Forms/Admin/ParametresForm.cs` | Seuils de validation (ADMIN) | Modification du seuil de montant (5 000 DT) et du seuil de remise (10 %). |
| `Controllers/AuthController.cs` | Logique de connexion | `Connecter` (vérifie le hash et le compte actif, ouvre la `Session`), `Deconnecter`, `Inscrire` (rôle CLIENT imposé + fiche client liée), `ChangerMotDePasse`. |
| `Controllers/UtilisateurController.cs` | Logique des comptes | `GetAll`, `CreerCompteInterne` (rôles internes uniquement), `ModifierRole`, `DefinirActif` (on ne peut pas se désactiver soi-même ni désactiver le dernier admin), `ReinitialiserMotDePasse`. |
| `Controllers/ParametreController.cs` | Seuils | `GetAll`, `Modifier` (ADMIN), `Lire` (utilisé par `CommandeController`). |

### 5.2 Clients

**Utilisateurs :** COMMERCIAL (gestion) ; ADMIN et COMPTABLE (consultation).

| Fichier | Rôle | Contenu |
|---|---|---|
| `GestionCommande/GestionClientForm.cs` | Fiches clients | Recherche, ajout, modification, suppression ; colonne « Compte » (client relié ou non à un compte) ; « Commandes du client » ; « Relier un compte ». |
| `Views/SelectionClientForm.cs` | Choisir un client | Fenêtre de recherche utilisée par `CommandeForm` et `ModifierCommandeForm`. |
| `Controllers/ClientController.cs` | Logique clients | `GetAll`, `Rechercher`, `Ajouter`, `Modifier` (email unique), `Supprimer` (refusé si le client a des commandes), `LierCompte`. |

Tables : `Client` (et `Utilisateur` via `Client.UtilisateurId`).

### 5.3 Produits et catégories

**Utilisateurs :** RESPONSABLE_STOCK (gestion, sauf le prix), ADMIN (prix de vente).

| Fichier | Rôle | Contenu |
|---|---|---|
| `GestionCommande/GestionArticleForm.cs` | Catalogue produits | Liste, ajout, modification, suppression ; catégorie, fournisseur principal, TVA, seuil minimum. Prix verrouillé sans le droit `ProduitsModifierPrix`. |
| `Views/SelectionArticleForm.cs` | Choisir un produit | Recherche utilisée par `CommandeForm` et `AjoutLigneCommandeForm`. |
| `Controllers/ArticleController.cs` | Logique produits | `GetAll` (avec catégorie et fournisseur), `Ajouter`, `Modifier` (prix réservé à l'ADMIN), `Supprimer` (refusé si le produit est utilisé). |
| `Controllers/CategorieController.cs` | Catégories | `GetAll` (liste déroulante). |

Tables : `Article`, `Categorie`, `Fournisseur`.

### 5.4 Commandes (cœur de l'application)

**Utilisateurs :** COMMERCIAL (création, validation des commandes des autres), ADMIN
(validation des commandes d'un commercial), CLIENT (ses propres commandes).

```mermaid
flowchart LR
    CF[CommandeForm] --> CC[CommandeController]
    LCF[ListeCommandesForm] --> CC
    MCF[ModifierCommandeForm] --> CC
    VCF[ValidationCommandesForm] --> CC
    CDF[CommandeDetailForm] --> CC
    LCF --> CDF & MCF & CF
    MCF --> ALF[AjoutLigneCommandeForm]
    CF --> SEL[Views : SelectionClient / SelectionArticle]
    CC --> W[WorkflowCommande]
    CC --> SO[StockOperations]
    CC --> PC[ParametreController.Lire]
    CC --> T[(Commande, LigneCommande,<br/>HistoriqueStatutCommande, Article)]
```

| Fichier | Rôle | Contenu |
|---|---|---|
| `GestionCommande/CommandeForm.cs` | Nouvelle commande | Choix du client et des produits (fenêtres de `Views`), quantités, remise %, total. Appelle `Creer` puis affiche le résultat : validée automatiquement, ou en attente avec les motifs. Propose la facture si l'utilisateur en a le droit. |
| `Forms/Commandes/ListeCommandesForm.cs` | Liste des commandes | Filtres (dates, statut), couleur par statut ; actions selon les droits : détail, modifier, annuler, facturer, imprimer. |
| `Forms/Commandes/ModifierCommandeForm.cs` | Modifier une commande | Client, adresse, remise, lignes (ajout via `AjoutLigneCommandeForm`, suppression, quantités). Possible seulement si la commande est en attente ou validée et non facturée. Le contrôle automatique est refait. |
| `Forms/Commandes/AjoutLigneCommandeForm.cs` | Ajouter une ligne | Choix d'un produit (`SelectionArticleForm`) et d'une quantité ; renvoie `ArticleChoisi`. |
| `Forms/Commandes/ValidationCommandesForm.cs` | File « à valider » | Commandes en attente que l'utilisateur a le droit de décider ; Valider, Refuser (motif obligatoire), Détail. |
| `Forms/Commandes/CommandeDetailForm.cs` | Détail d'une commande | En-tête, lignes, totaux, historique des statuts. Réutilisé par plusieurs écrans. |
| `Controllers/CommandeController.cs` | Logique des commandes | `Creer` (contrôle automatique : montant > seuil, remise > seuil ou stock insuffisant → EN_ATTENTE_VALIDATION, sinon VALIDEE et stock retiré), `Valider`, `Refuser`, `Annuler` (stock réintégré), `DemarrerPreparation`, `TerminerPreparation`, `ModifierCommande`, `GetCommandes` (un client ne voit que les siennes), `GetCommandesAValider`, `GetDetail`, `GetHistorique`, `EstFacturee`. `VerifierDroitDecision` : un commercial ne décide pas sur ses propres commandes. `Enregistrer` est conservé pour compatibilité. |

Tables : `Commande`, `LigneCommande`, `HistoriqueStatutCommande` ; `Article` et
`MouvementStock` pour le stock.

### 5.5 Stock et préparation

**Utilisateurs :** RESPONSABLE_STOCK.

| Fichier | Rôle | Contenu |
|---|---|---|
| `Forms/Stock/GestionStockForm.cs` | État du stock | Stock et seuil par produit, alerte « sous le seuil » ; entrée, sortie et inventaire manuels (motif obligatoire, réservés à `StockGerer`). |
| `Forms/Stock/HistoriqueStockForm.cs` | Mouvements de stock | Historique filtrable (produit, dates, type) : date, type, quantité, stock après, commande, motif, auteur, fournisseur. |
| `Forms/Stock/PreparationForm.cs` | Préparation des commandes | Commandes VALIDEE à préparer → « Démarrer » (EN_PREPARATION) → « Terminer » (PRETE). Le stock a déjà été retiré à la validation. |
| `Controllers/StockController.cs` | Logique du stock | `EnregistrerEntree`, `EnregistrerSortie`, `Ajuster` (inventaire), `GetArticlesSousSeuil`, `GetHistorique`. |

Tables : `Article.StockActuel`, `MouvementStock`.
Règle : le stock est **retiré au passage à VALIDEE** et **réintégré** en cas d'annulation ou de retour.

### 5.6 Fournisseurs et achats (approvisionnement)

**Utilisateurs :** RESPONSABLE_STOCK (fiches, réceptions), COMPTABLE (paiements, soldes).

```mermaid
flowchart LR
    FF[FournisseursForm] --> FC[FournisseurController]
    FF --> FFF[FicheFournisseurForm] --> AC[AchatController]
    AF[AchatsForm] --> RF[ReceptionForm] --> AC
    AC --> SO[StockOperations]
    AC --> T[(AchatFournisseur, DetailAchat,<br/>PaiementFournisseur, MouvementStock)]
    FC --> T2[(Fournisseur)]
```

| Fichier | Rôle | Contenu |
|---|---|---|
| `Forms/Achats/FournisseursForm.cs` | Fournisseurs | Liste et recherche ; ajout et modification (`FournisseurDialog`) ; désactivation au lieu de suppression ; `FicheFournisseurForm` : achats, paiements, avances et solde, avec saisie et annulation de paiement (motif). |
| `Forms/Achats/AchatsForm.cs` | Réceptions de marchandise | Liste des achats ; `ReceptionForm` : fournisseur actif, n° de bon, lignes (produit, quantité, prix d'achat ; classe `LigneSaisie`) ; annulation avec motif. |
| `Controllers/FournisseurController.cs` | Fiches fournisseurs | `Rechercher`, `GetActifs`, `Ajouter`, `Modifier` (email unique), `DefinirActif`. |
| `Controllers/AchatController.cs` | Achats et dettes | `EnregistrerReception` (achat + entrées de stock dans **une seule transaction**), `AnnulerAchat` (refusé s'il y a des paiements ou si le stock a été consommé), `GetAchats`, `GetDetailAchat`, `EnregistrerPaiement` (règlement ≤ reste à payer, ou avance si aucun achat n'est choisi), `AnnulerPaiement`, `GetPaiements`, `GetSynthese`, `GetSoldesFournisseurs`, `GetTotalDettes`, `GetDepensesParMois`. Le **solde est toujours calculé**, jamais stocké. |

### 5.7 Livraisons

**Utilisateurs :** RESPONSABLE_LOGISTIQUE (planification), LIVREUR (exécution).

```mermaid
flowchart LR
    LF[LivraisonsForm] --> PD[PlanificationDialog]
    LF --> LC[LivraisonController]
    MLF[MesLivraisonsForm] --> LC
    LC --> W[WorkflowCommande]
    LC --> SO[StockOperations]
    LC --> T[(Livraison, HistoriqueLivraison,<br/>Commande)]
    LC --> BO[BonLivraisonOperations]
    BLC[BonLivraisonController] --> BO
    BLF[BonsLivraisonForm] --> BLC
    BDF[BonLivraisonDetailForm] --> BLC
    BDF --> BLI[BonLivraisonImpression]
    LF & MLF --> BDF
    BO --> TB[(BonLivraison,<br/>LigneBonLivraison)]
```

| Fichier | Rôle | Contenu |
|---|---|---|
| `Forms/Logistique/LivraisonsForm.cs` | Planification et suivi | Commandes PRETE à planifier ; `PlanificationDialog` (livreur, date, adresse) ; réaffectation ; enregistrement d'un retour (stock réintégré, commande annulée) ; historique ; colonne et bouton « Bon de livraison » (ouvrir, ou émettre pour une livraison antérieure sans bon). |
| `Forms/Logistique/MesLivraisonsForm.cs` | Écran du livreur | Uniquement ses livraisons : Bon de livraison, Démarrer, Confirmer (saisie du réceptionnaire avec `ReceptionDialog`, sauf si le client a déjà confirmé), Signaler un échec (commentaire obligatoire) ; produits à livrer. |
| `Forms/Logistique/BonsLivraisonForm.cs` | Liste des bons | Recherche par numéro, commande, client, livreur ; filtres statut et période d'émission (lecture seule). |
| `Forms/Logistique/BonLivraisonDetailForm.cs` | Détail d'un bon | En-tête, articles, réception ; aperçu, impression, PDF ; bouton « Confirmer la réception » pour le client. Contient aussi `ReceptionDialog` (saisie du livreur). |
| `Forms/Logistique/BonLivraisonImpression.cs` | Document imprimable | Même principe que `FactureImpression` : logo facultatif (`Societe.Logo`), société, n° du bon, client, livreur, tableau quantités prévues / livrées, observations, réception, signatures livreur et client. |
| `Controllers/LivraisonController.cs` | Logique des livraisons | `GetCommandesPretes`, `GetLivreurs`, `Planifier` (commande → EN_COURS_LIVRAISON **+ émission du bon dans la même transaction**), `Reaffecter`, `Demarrer`, `Confirmer` (sans saisie : livraison sans bon ou déjà confirmée par le client), `ConfirmerAvecReception` (réceptionnaire obligatoire, bon RECEPTIONNE, commande → LIVREE), `SignalerEchec` (commande → PRETE, bon NON_LIVRE), `EnregistrerRetour` (refusé si la commande est facturée), `GetLivraisons` (un livreur ne voit que les siennes ; inclut le n° du bon), `GetArticlesALivrer`, `GetHistorique`. Statuts : PLANIFIEE → EN_COURS → LIVREE ou ECHEC → RETOURNEE. |
| `Controllers/BonLivraisonController.cs` | Bons de livraison | `Generer` (logistique), `GetParId`, `GetParNumero`, `GetIdParLivraison`, `GetParCommande`, `GetParLivreur`, `Rechercher`, `GetLivreurs`, `ConfirmerReceptionClient` (client propriétaire, mode ELECTRONIQUE). Périmètre appliqué dans la requête : tout (BonsLivraisonConsulter), ses livraisons (livreur), ses commandes (client). |
| `Controllers/Internal/BonLivraisonOperations.cs` | Règles partagées du bon | `Emettre` (doublon refusé, quantités = commandées − déjà réceptionnées, copies figées, trace dans l'historique), `ConfirmerReception` (réception complète), `MarquerNonLivre`. |

Statuts du bon : EMIS → RECEPTIONNE (signature papier ou confirmation électronique) ou NON_LIVRE
(échec ; la replanification émet un nouveau bon). Au plus un bon par livraison (index unique).

### 5.8 Facturation et paiements clients

**Utilisateurs :** COMPTABLE ; CLIENT (consultation de ses factures).

| Fichier | Rôle | Contenu |
|---|---|---|
| `Forms/Facturation/ComptabiliteForm.cs` | Tableau du comptable | Commandes à facturer, factures impayées ; `PaiementClientDialog` (montant, mode, référence) ; `PaiementsFactureForm` (liste des paiements d'une facture, annulation avec motif). |
| `Forms/Facturation/ListeFacturesForm.cs` | Liste des factures | Filtres (dates, statut de paiement), payé / reste à payer, impression, paiements. |
| `Forms/Facturation/FactureImpression.cs` | Impression de facture | Mise en page (en-tête société, client, lignes, remise, TVA, timbre, TTC) ; aperçu, impression, export PDF. |
| `Controllers/FactureController.cs` | Logique de facturation | `GenererDepuisCommande` (possible dès VALIDEE ; copie figée des données client et produits ; remise appliquée, TVA calculée sur le net), `GetFacture`, `GetNumeroFactureDeCommande`, `GetFactures`, `GetPaiements`, `EnregistrerPaiement` (plafonné au reste à payer ; statut NON_PAYEE → PARTIELLEMENT_PAYEE → PAYEE), `AnnulerPaiement`. |

Tables : `Facture`, `LigneFacture`, `Paiement`.

### 5.9 Espace client

**Utilisateur :** CLIENT.

| Fichier | Rôle | Contenu |
|---|---|---|
| `Forms/Client/EspaceClientForm.cs` | Portail du client | Ses commandes (détail via `CommandeDetailForm`), suivi de livraison, ses factures (impression). Données filtrées par `Session.Utilisateur.CodeClient` **dans les contrôleurs**. |

### 5.10 Statistiques (pilotage)

**Utilisateurs :** ADMIN, COMMERCIAL.

| Fichier | Rôle | Contenu |
|---|---|---|
| `Forms/Analytics/TableauDeBordForm.cs` | Tableau de bord | Cartes KPI (chiffre d'affaires, commandes en attente, livrées, refusées, livraisons réussies ou échouées, stock sous le seuil), graphiques MS Chart : évolution par période, répartition par statut, top produits, top clients. |
| `Controllers/StatistiquesController.cs` | Calculs | `GetIndicateurs`, `GetCommandesParPeriode` (jour, mois, année), `GetCommandesParStatut`, `GetTopArticles`, `GetTopClients`. Le chiffre d'affaires ne compte que les commandes validées et au-delà, remise déduite. |

---

## 6. Qui fait quoi : rôles × modules

| Module | ADMIN | COMMERCIAL | RESP. STOCK | RESP. LOGISTIQUE | LIVREUR | COMPTABLE | CLIENT |
|---|---|---|---|---|---|---|---|
| Comptes, seuils | ✔ | | | | | | |
| Clients | consulter | ✔ | | | | consulter | |
| Produits | consulter + prix | consulter | ✔ (hors prix) | | | | |
| Commandes | consulter, valider | créer, modifier, valider, annuler | consulter, préparer | consulter | | consulter | les siennes |
| Stock | consulter | consulter | ✔ | | | | |
| Fournisseurs | ✔ | | ✔ | | | consulter | |
| Réceptions (achats) | consulter | | ✔ | | | consulter | |
| Paiements fournisseurs | consulter soldes | | | | | ✔ | |
| Livraisons | consulter | consulter | | planifier | ses livraisons | | suivre les siennes |
| Bons de livraison | consulter | consulter | consulter | émettre, consulter | ses bons, saisir la réception | consulter | les siens, confirmer la réception |
| Factures / paiements clients | consulter | | | | | ✔ | les siennes |
| Statistiques | ✔ | ✔ | | | | | |

La matrice exacte est dans `Controllers/Securite/Autorisation.cs`.

---

## 7. Base de données

| Fichier | Rôle |
|---|---|
| `Database/01_Evolution_Stock_Facturation.sql` | Stock, mouvements, factures (à exécuter en premier). |
| `Database/02_Evolution_ERP.sql` | Rôles, utilisateurs, workflow, livraisons, paiements, fournisseurs, achats ; compte admin initial. |
| `Database/03_Bon_Livraison.sql` | Bons de livraison clients (`BonLivraison`, `LigneBonLivraison`). |
| `Database/RELATIONS.md` | Les 21 tables, les 39 relations, le diagramme de classes. |

Les scripts sont **idempotents** : on peut les relancer sans perte de données.
Attention, ils commencent par `USE GestionCommande;`.

---

## 8. Ajouter une fonctionnalité : la marche à suivre

1. **Base** : ajouter la colonne ou la table dans un nouveau script `Database/03_….sql` (idempotent).
2. **Modèle EF** : dans Visual Studio, ouvrir `GestionCommandeModel.edmx`, puis *Mettre à jour à partir
   de la base*, puis *Exécuter l'outil personnalisé* sur les deux fichiers `.tt`.
3. **Models** : propriété calculée dans `Partials/`, ou objet de lecture dans `Dto/`.
4. **Permission** : ajouter une valeur à `enum Permission` et l'attribuer aux rôles dans `Autorisation.cs`.
5. **Contrôleur** : nouvelle méthode qui commence par `Autorisation.Exiger(...)`, valide avec
   `Verification`, lève une exception de `Controllers/Exceptions` en cas de refus, et enregistre
   avec `ctx.Sauvegarder()`.
6. **Écran** : formulaire dans `Forms/<Module>/`, style avec `Theme` / `Composants`, erreurs avec
   `Ui.Erreur`, et entrée dans `ShellForm.EntreesMenu()` avec sa permission.
7. **Projet** : ajouter le nouveau fichier au `.csproj` (Visual Studio le fait automatiquement).
