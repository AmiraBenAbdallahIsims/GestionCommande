# SmartCommande ERP
### Système intégré de gestion des commandes, du stock, des livraisons et de la facturation

> Application de bureau Windows Forms · .NET Framework 4.7.2 · SQL Server · Entity Framework 6
> (Database First)

---

## Sommaire

1. [Présentation générale](#1-présentation-générale)
2. [Technologies utilisées](#2-technologies-utilisées)
3. [Architecture](#3-architecture)
4. [Suivi du projet](#4-suivi-du-projet)
5. [Installation et démonstration](#5-installation-et-démonstration)
6. [Documentation du projet](#6-documentation-du-projet)

---

## 1. Présentation générale

### 1.1 Contexte

Dans une PME commerciale, une commande passe par plusieurs services : le service commercial la
saisit, le magasin la prépare, la logistique la livre, et la comptabilité la facture et
l'encaisse. Quand ces services travaillent avec des fichiers séparés, il en résulte des ventes
sans stock, des livraisons oubliées, des factures en double et aucun historique fiable.

### 1.2 Objectif

**SmartCommande ERP** réunit ces services dans **une seule application** reliée à **une seule base
de données**. Chaque employé se connecte avec son rôle et ne voit que son travail. La commande
avance d'un service à l'autre selon un circuit contrôlé :

```
Client / Commercial ─► Validation ─► Préparation ─► Livraison ─► Facturation ─► Paiement
```

### 1.3 Fonctionnalités principales

| Domaine | Ce que fait l'application |
|---|---|
| **Ventes** | Fiches clients ; saisie des commandes avec affichage de la disponibilité du stock ; contrôle automatique selon des seuils de montant et de remise ; validation ou refus motivé ; modification ; annulation et demandes d'annulation |
| **Stock** | Catalogue des produits ; entrées, sorties et inventaires ; historique des mouvements ; alertes sous le seuil minimum ; stock jamais négatif |
| **Achats** | Fournisseurs ; réceptions de marchandise (entrée en stock automatique) ; paiements, avances et soldes fournisseurs |
| **Logistique** | Préparation des commandes ; planification des livraisons et affectation des livreurs ; bons de livraison imprimables et PDF ; confirmation de réception (signature ou confirmation électronique du client) ; échecs et retours |
| **Finance** | Factures avec TVA, remise et timbre fiscal ; paiements clients partiels ; impression et PDF |
| **Pilotage** | Tableau de bord : chiffre d'affaires, commandes par période et par statut, meilleurs produits et clients |
| **Administration** | Comptes utilisateurs et rôles ; seuils de validation |
| **Espace client** | Inscription en ligne ; commandes, suivi des livraisons, bons de livraison et factures du client |

### 1.4 Les acteurs

| Rôle | Mission |
|---|---|
| Administrateur | Comptes, rôles, seuils, prix de vente, supervision |
| Commercial | Clients et commandes, validation des commandes des autres |
| Responsable stock | Produits, stock, fournisseurs, réceptions, préparation |
| Responsable logistique | Planification des livraisons, bons de livraison |
| Livreur | Exécution de ses livraisons |
| Comptable | Factures, paiements clients et fournisseurs |
| Client | Ses commandes, livraisons et factures |

Les besoins détaillés de chaque rôle sont décrits dans
**[BESOINS_FONCTIONNELS.md](BESOINS_FONCTIONNELS.md)**.

### 1.5 Le circuit d'une commande

```mermaid
stateDiagram-v2
    [*] --> EN_ATTENTE_VALIDATION : commande client,<br/>ou seuil dépassé
    [*] --> VALIDEE : commande normale<br/>(contrôle automatique)
    EN_ATTENTE_VALIDATION --> VALIDEE : commercial / admin valide
    EN_ATTENTE_VALIDATION --> REFUSEE : refus motivé
    VALIDEE --> EN_PREPARATION : responsable stock
    EN_PREPARATION --> PRETE : responsable stock
    PRETE --> EN_COURS_LIVRAISON : logistique planifie
    EN_COURS_LIVRAISON --> LIVREE : livreur confirme
    EN_COURS_LIVRAISON --> PRETE : échec de livraison
    EN_ATTENTE_VALIDATION --> ANNULEE
    VALIDEE --> ANNULEE
    PRETE --> ANNULEE : retour / annulation acceptée
    LIVREE --> [*]
    REFUSEE --> [*]
    ANNULEE --> [*]
```

- **Contrôle automatique :** une commande est mise en attente si son montant HT dépasse le seuil
  (5 000 DT par défaut), si la remise dépasse le seuil (10 %) ou si le stock est insuffisant. Une
  commande passée par un client est **toujours** examinée par un commercial.
- **Stock :** il est retiré au passage à « Validée » et réintégré en cas d'annulation ou de retour.
- **Facture :** elle peut être émise dès que la commande est validée. Une commande facturée n'est
  plus modifiable ni annulable.

---

## 2. Technologies utilisées

| Élément | Choix | Pourquoi |
|---|---|---|
| Langage | C# | Langage du cours, typage fort |
| Interface | Windows Forms (.NET Framework 4.7.2) | Application de bureau pour un usage en entreprise |
| Base de données | Microsoft SQL Server | Transactions, contraintes d'intégrité (clés étrangères, `CHECK`, index uniques) |
| Accès aux données | Entity Framework 6, **Database First** (EDMX + génération T4) | Les classes C# sont générées à partir des tables existantes |
| Graphiques | MS Chart (`System.Windows.Forms.DataVisualization`) | Tableau de bord |
| Impression | `PrintDocument` ; PDF par l’imprimante « Microsoft Print to PDF » de Windows | Factures et bons de livraison |
| Outils | Visual Studio, SQL Server Management Studio, Git et GitHub | Développement, base de données, travail en équipe |

---

## 3. Architecture

### 3.1 Architecture en couches

L'application suit une **architecture en couches** (proche du modèle MVC) : chaque couche a une seule
responsabilité, et ne connaît que la couche du dessous.

```
┌───────────────────────────────────────────────────────────────────────────┐
│ PRÉSENTATION     GestionCommande (.exe) + Views                           │
│                  Écrans WinForms : afficher, saisir, appeler un contrôleur │
├───────────────────────────────────────────────────────────────────────────┤
│ MÉTIER           Controllers                                              │
│                  Droits par rôle, règles de gestion, workflow, transactions │
├───────────────────────────────────────────────────────────────────────────┤
│ ACCÈS AUX        DataAccess                                               │
│ DONNÉES          DbContext Entity Framework 6 (GestionCommandeEntities)    │
├───────────────────────────────────────────────────────────────────────────┤
│ DONNÉES          Models (entités, DTO, constantes)  ↔  SQL Server           │
└───────────────────────────────────────────────────────────────────────────┘
```

**Règle d'or :** un écran n'accède **jamais** directement à la base. Il appelle toujours un
contrôleur, qui vérifie les droits, applique les règles et enregistre.

### 3.2 Les 5 projets de la solution

```mermaid
flowchart LR
    GC["GestionCommande<br/>écrans (.exe)"] --> V["Views<br/>fenêtres de sélection"]
    GC --> C["Controllers<br/>logique métier"]
    GC --> M["Models<br/>entités, DTO"]
    V --> C
    V --> M
    C --> DA["DataAccess<br/>Entity Framework 6"]
    C --> M
    DA --> M
    DA --> DB[("SQL Server<br/>GestionCommande")]
```

| Projet | Type | Contenu |
|---|---|---|
| **Models** | Bibliothèque | 21 entités générées (une par table), compléments (`Partials/`), objets de lecture (`Dto/`), constantes de statuts et de rôles |
| **DataAccess** | Bibliothèque | Modèle EDMX, `GestionCommandeEntities` (21 `DbSet`), `ContexteFactory` |
| **Controllers** | Bibliothèque | 14 contrôleurs métier, plus la sécurité (`Securite/`), le workflow (`Workflow/`), les opérations internes (`Internal/`) et les exceptions métier (`Exceptions/`) |
| **Views** | Bibliothèque WinForms | Fenêtres de sélection d'un client et d'un produit, réutilisées par les écrans de commande |
| **GestionCommande** | Application WinForms | Connexion, fenêtre principale à menu latéral, un écran par fonctionnalité, thème graphique commun |

### 3.3 Organisation des fichiers

```
GestionCommande/                      (racine de la solution)
├── Models/                 entités générées, Partials/, Dto/, StatutCommande.cs
├── DataAccess/             GestionCommandeModel.edmx, Context.tt/.cs, ContexteFactory.cs
├── Controllers/
│   ├── *Controller.cs      Auth, Utilisateur, Parametre, Client, Categorie, Article, Commande,
│   │                       Stock, Fournisseur, Achat, Livraison, BonLivraison, Facture, Statistiques
│   ├── Securite/           Autorisation (rôles → permissions), Session, MotDePasse
│   ├── Workflow/           WorkflowCommande (transitions de statut + historique)
│   ├── Internal/           StockOperations, BonLivraisonOperations, Verification, ContexteExtensions
│   └── Exceptions/         BusinessException et ses 6 sous-classes
├── Views/                  SelectionClientForm, SelectionArticleForm
├── GestionCommande/        application
│   ├── Program.cs, App.config
│   ├── CommandeForm.cs, GestionClientForm.cs, GestionArticleForm.cs
│   └── Forms/
│       ├── Auth/  Shell/  Commun/  Commandes/  Stock/  Achats/
│       └── Logistique/  Facturation/  Analytics/  Admin/  Client/
└── Database/               scripts SQL de création et d'évolution, RELATIONS.md
```

### 3.4 Le chemin d'une action

Exemple : un commercial valide une commande en attente.

```mermaid
sequenceDiagram
    actor U as Commercial
    participant F as Écran (ValidationCommandesForm)
    participant C as CommandeController
    participant A as Autorisation
    participant W as WorkflowCommande
    participant S as StockOperations
    participant DB as SQL Server

    U->>F: clic « Valider »
    F->>C: Valider(n° commande)
    C->>A: Exiger(CommandesValider)
    C->>C: n'est pas sa propre commande ?
    C->>S: retrait du stock (UPDATE atomique)
    S->>DB: UPDATE … WHERE stock suffisant
    C->>W: ChangerStatut(EN_ATTENTE → VALIDEE) + historique
    C->>DB: enregistrement (une seule transaction)
    C-->>F: succès, ou exception métier
    F-->>U: message de confirmation ou d'erreur
```

### 3.5 Les mécanismes clés

| Mécanisme | Où | Principe |
|---|---|---|
| **Droits par rôle** | `Controllers/Securite/Autorisation.cs` | Une matrice unique rôle → permissions. Chaque méthode métier commence par `Autorisation.Exiger(...)`, et le menu n'affiche que les écrans autorisés. |
| **Workflow** | `Controllers/Workflow/WorkflowCommande.cs` | Seul endroit où le statut d'une commande change. Il vérifie que la transition est permise et enregistre l'historique (qui, quand, motif). |
| **Stock sans survente** | `Controllers/Internal/StockOperations.cs` | `UPDATE Article SET StockActuel = StockActuel - q WHERE StockActuel - q >= 0` : SQL Server refuse un retrait qui rendrait le stock négatif, même avec plusieurs postes en même temps. |
| **Transactions** | Contrôleurs | Les opérations liées (commande + stock, réception + stock, planification + bon de livraison) réussissent ou échouent ensemble. |
| **Erreurs métier** | `Controllers/Exceptions/` + `Ui.Erreur` | Toute règle non respectée lève une `BusinessException` dont le message est affiché à l'utilisateur. Les autres erreurs sont traitées comme des pannes techniques. |
| **Mots de passe** | `Controllers/Securite/MotDePasse.cs` | Hachage PBKDF2-SHA256 avec sel aléatoire. Le mot de passe n'est jamais stocké en clair. |
| **Interface homogène** | `GestionCommande/Forms/Commun/` | `Theme` (couleurs, grilles, pastilles de statut), `Composants` (cartes, barres d'actions), `Ui` (messages, colonnes) appliqués à tous les écrans. |

### 3.6 Modèle de données

21 tables, regroupées par domaine :

| Domaine | Tables |
|---|---|
| Sécurité et paramètres | `Role`, `Utilisateur`, `ParametreValidation` |
| Ventes | `Client`, `Categorie`, `Article`, `Commande`, `LigneCommande`, `HistoriqueStatutCommande` |
| Facturation | `Facture`, `LigneFacture`, `Paiement` |
| Logistique | `Livraison`, `HistoriqueLivraison`, `BonLivraison`, `LigneBonLivraison` |
| Stock et achats | `Fournisseur`, `MouvementStock`, `AchatFournisseur`, `DetailAchat`, `PaiementFournisseur` |

Le diagramme de classes complet, avec les relations, les multiplicités et les énumérations, est
dans **[DIAGRAMME_CLASSES.md](DIAGRAMME_CLASSES.md)**. Le détail des tables et des contraintes SQL
est dans **[Database/RELATIONS.md](Database/RELATIONS.md)**.

---

## 4. Suivi du projet

### 4.1 Équipe

| Membre | Contribution (d'après l'historique Git) |
|---|---|
| Amira Ben Abdallah | Socle de l'application, bons de livraison, amélioration du design |
| Rahma Maalej | Actions d'annulation côté client, demandes d'annulation, fusion des fonctionnalités |
| *(à compléter)* | |

*Encadrant :* *(à compléter)*

### 4.2 Méthode de travail

- **Développement incrémental par lots.** Chaque lot ajoute un domaine fonctionnel complet : base
  de données, contrôleur, puis écrans.
- **Évolution contrôlée de la base.** Chaque lot qui modifie la base apporte son script SQL numéroté
  dans `Database/`. Ces scripts sont **idempotents** : on peut les relancer sans perte de données.
  Le modèle Entity Framework est ensuite régénéré (Database First).
- **Travail en équipe avec Git et GitHub.** Une branche principale `main`, des fonctionnalités
  développées en parallèle puis fusionnées (*merge*).
- **Validation par rôle.** Un compte de démonstration existe pour chaque rôle. Chaque lot est testé
  en déroulant le circuit complet d'une commande avec les différents comptes.

### 4.3 Les lots du projet

| Lot | Contenu | Script SQL | État |
|---|---|---|---|
| 1. Socle | Clients, produits, catégories, commandes et lignes de commande | `00_Schema_Initial.sql` | Terminé |
| 2. Stock et facturation | Stock, mouvements, factures et lignes de facture | `01_Evolution_Stock_Facturation.sql` | Terminé |
| 3. ERP multi-rôles | Rôles et comptes, droits, workflow de commande, seuils de validation, préparation, livraisons, paiements, fournisseurs, achats, tableau de bord, espace client | `02_Evolution_ERP.sql` | Terminé |
| 4. Bons de livraison | Émission automatique, impression et PDF, réception par signature ou confirmation électronique | `03_Bon_Livraison.sql` | Terminé |
| 5. Demandes d'annulation | Annulation par le client selon le statut, décision du commercial, remise en stock | `03_Demande_Annulation.sql` | Terminé |
| 6. Ergonomie | Thème graphique commun, alignement des grilles, pastilles de statut, pages Profil et Seuils modernisées | — | Terminé, non commité |
| 7. Disponibilité du stock à la commande | « Disponible » / « Stock épuisé » devant chaque produit, blocage des produits épuisés, alerte de quantité | — | Terminé, non commité |
| 8. Documentation | README, architecture, rôles, besoins fonctionnels, diagramme de classes | — | En cours |

### 4.4 Historique des versions (Git)

| Date | Auteur | Commit |
|---|---|---|
| 27/11/2026 | Amira Ben Abdallah | Initial commit, puis « version 0 » |
| 27/11/2026 | Amira Ben Abdallah | « version stable » |
| 27/11/2026 | Amira Ben Abdallah | « version finale » (ERP multi-rôles complet) |
| 03/12/2026 | Amira Ben Abdallah | `feat: implement delivery note management` (bons de livraison) |
| 03/12/2026 | Rahma Maalej | Actions d'annulation de commande côté client |
| 03/12/2026 | Rahma Maalej | Fusion des demandes d'annulation et des bons de livraison |
| 03/12/2026 | Amira Ben Abdallah | « design amélioré » |

### 4.5 Difficultés rencontrées et solutions

| Difficulté | Solution |
|---|---|
| Deux postes qui valident en même temps pourraient vendre le même stock | Retrait du stock par un `UPDATE` conditionnel atomique (`StockOperations`) dans la transaction de la commande |
| Les droits ne doivent pas reposer seulement sur l'interface | Matrice de permissions unique, vérifiée au début de chaque méthode de contrôleur |
| Un document émis ne doit pas changer si la fiche client ou produit est modifiée | Copies figées dans la facture et le bon de livraison (nom, adresse, prix, désignation) |
| Fusion de deux fonctionnalités développées en parallèle (annulation et bons de livraison) | Fusion Git, puis script SQL d'évolution exécuté sur la base de chacun |
| Chaîne de connexion différente selon le poste (nom de l'instance SQL Server) | Paramètre `data source` à adapter dans `App.config` |
| Génération T4 du `DbContext` qui laisse un fichier vide dans Visual Studio | Restauration du fichier généré depuis Git. Ne pas régénérer le modèle sans modification de la base. |
| Grilles mal alignées et textes tronqués sur petit écran | Style commun des grilles (`Theme.Grille`) : largeurs minimales calculées, alignement des en-têtes, défilement horizontal |

### 4.6 Perspectives

- Appliquer le contrôle de disponibilité du stock aux écrans de modification de commande.
- Notifications (e-mail) au client lors des changements de statut.
- Tests unitaires automatisés des contrôleurs (règles de workflow, stock, droits).
- Gestion des avoirs pour les commandes facturées puis retournées.

---

## 5. Installation et démonstration

1. Exécuter dans l'ordre, sur SQL Server, les scripts du dossier `Database/` :
   `00_Schema_Initial.sql`, `01_Evolution_Stock_Facturation.sql`, `02_Evolution_ERP.sql`,
   `03_Demande_Annulation.sql`, puis `03_Bon_Livraison.sql`.
2. Adapter `data source` dans `GestionCommande/App.config` (chaîne `GestionCommandeEntities`), par
   exemple `.\SQLEXPRESS` ou le nom de votre instance.
3. Ouvrir `GestionCommande.slnx` dans Visual Studio, régénérer la solution, puis lancer le projet
   `GestionCommande`.
4. Se connecter avec le compte administrateur **admin@erp.local** / **Admin@2026**.

**Comptes de démonstration** (mot de passe **Demo@2026**) : `commercial@erp.local`,
`stock@erp.local`, `logistique@erp.local`, `livreur@erp.local`, `comptable@erp.local`,
`client@erp.local`.

**Scénario de démonstration conseillé :**
1. **Client :** nouvelle commande ; observer « Disponible » / « Stock épuisé » et l'alerte de quantité.
2. **Commercial :** « Commandes à valider » → valider la commande.
3. **Responsable stock :** « Préparation » → démarrer, puis marquer prête.
4. **Responsable logistique :** « Livraisons » → planifier et affecter le livreur. Le bon de
   livraison est émis.
5. **Livreur :** « Mes livraisons » → démarrer, puis confirmer avec le nom du réceptionnaire.
6. **Comptable :** « À facturer » → générer la facture, puis enregistrer un paiement.
7. **Client :** consulter la commande livrée, le bon de livraison et la facture (PDF).

---

## 6. Documentation du projet

| Document | Contenu |
|---|---|
| [PRESENTATION_PROJET.md](PRESENTATION_PROJET.md) | Ce document : présentation, architecture, suivi |
| [BESOINS_FONCTIONNELS.md](BESOINS_FONCTIONNELS.md) | Besoins fonctionnels de chaque rôle |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Architecture technique détaillée, rôle de chaque fichier |
| [ROLES.md](ROLES.md) | Rôles et droits, côté code |
| [DIAGRAMME_CLASSES.md](DIAGRAMME_CLASSES.md) | Diagrammes de classes (modèle métier et architecture) |
| [Database/RELATIONS.md](Database/RELATIONS.md) | Tables, relations et contraintes SQL |
| [README.md](README.md) | Mise en route rapide |
