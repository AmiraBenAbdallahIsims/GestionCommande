# Diagramme de classes — GestionCommande ERP

Ce document décrit les classes du projet et les relations entre elles, pour dessiner le
diagramme de classes UML. Il a deux parties :

- **Partie A — Modèle métier** : les 21 classes d'entités (une par table, générées par
  Entity Framework 6 Database First dans `Models/`), leurs attributs et leurs associations.
- **Partie B — Architecture applicative** : les classes de code (écrans, contrôleurs,
  sécurité, accès aux données, exceptions) et leurs dépendances.

Les diagrammes sont écrits en **Mermaid** : GitHub et VS Code (extension *Markdown Preview
Mermaid Support*) les affichent directement. On peut aussi les recopier dans StarUML, draw.io
ou Visual Paradigm. Le détail des clés étrangères et des contraintes SQL se trouve dans
[Database/RELATIONS.md](Database/RELATIONS.md).

---

## 0. Notation utilisée

| Relation UML | Mermaid | Signification dans ce projet |
|---|---|---|
| Association | `A "1" --> "0..*" B : rôle` | Une clé étrangère : B référence A |
| Composition | `A "1" *-- "1..*" B` | B n'existe pas sans A (lignes, historiques) |
| Classe d'association | (note) | Classe qui porte les données d'un lien n—n |
| Héritage | `A <\|-- B` | B est une sorte de A (exceptions, formulaires) |
| Dépendance | `A ..> B : utilise` | A appelle B sans le conserver comme attribut |
| Énumération | `<<enumeration>>` | Liste fermée de valeurs (contrainte `CHECK` en base) |

**Convention :** les attributs clés étrangères (`CodeClient`, `IdLivreur`…) ne sont **pas**
répétés dans les classes du diagramme : en UML, ils sont représentés par l'association. Seuls
les identifiants propres (clé primaire) et les données métier sont listés.

---

# Partie A — Modèle métier

## A.1 Les classes par domaine

| Domaine | Classes |
|---|---|
| Sécurité et paramètres | `Role`, `Utilisateur`, `ParametreValidation` |
| Ventes | `Client`, `Categorie`, `Article`, `Commande`, `LigneCommande`, `HistoriqueStatutCommande` |
| Facturation | `Facture`, `LigneFacture`, `Paiement` |
| Logistique | `Livraison`, `HistoriqueLivraison`, `BonLivraison`, `LigneBonLivraison` |
| Stock et achats | `Fournisseur`, `MouvementStock`, `AchatFournisseur`, `DetailAchat`, `PaiementFournisseur` |

## A.2 Les relations, classées par type

### Compositions (la partie disparaît avec le tout)

| Tout | Partie | Multiplicité | Remarque |
|---|---|---|---|
| Commande | LigneCommande | 1 — 1..\* | Les articles commandés |
| Commande | HistoriqueStatutCommande | 1 — 1..\* | Chaque changement de statut |
| Facture | LigneFacture | 1 — 1..\* | Lignes figées de la facture |
| Livraison | HistoriqueLivraison | 1 — 1..\* | Chaque changement de statut de livraison |
| BonLivraison | LigneBonLivraison | 1 — 1..\* | Articles du bon de livraison |
| AchatFournisseur | DetailAchat | 1 — 1..\* | Articles reçus |

### Classes d'association (lien n—n qui porte des données)

| Classe | Relie | Données portées |
|---|---|---|
| **LigneCommande** | Commande ↔ Article | `Quantite`, `PrixUnitaire` (prix figé) |
| **DetailAchat** | AchatFournisseur ↔ Article | `Quantite`, `PrixAchatUnitaire` |

### Associations métier

| Classe A | Multiplicité | Classe B | Rôle (sens métier) |
|---|---|---|---|
| Role | 1 — 0..\* | Utilisateur | a pour rôle |
| Utilisateur | 0..1 — 0..1 | Client | compte de connexion du client |
| Utilisateur | 0..1 — 0..\* | ParametreValidation | a modifié le seuil |
| Categorie | 1 — 0..\* | Article | classe |
| Fournisseur | 0..1 — 0..\* | Article | fournisseur principal |
| Client | 1 — 0..\* | Commande | passe |
| Utilisateur | 0..1 — 0..\* | Commande | a créé |
| Utilisateur | 0..1 — 0..\* | Commande | a validé / refusé |
| Article | 1 — 0..\* | LigneCommande | est commandé |
| Utilisateur | 0..1 — 0..\* | HistoriqueStatutCommande | auteur (vide = automatique) |
| Commande | 1 — 0..1 | Facture | est facturée par |
| Facture | 1 — 0..\* | Paiement | est réglée par |
| Utilisateur | 1 — 0..\* | Paiement | a saisi |
| Commande | 1 — 0..\* | Livraison | est livrée par (nouvelle tentative après échec) |
| Utilisateur | 1 — 0..\* | Livraison | livreur affecté |
| Utilisateur | 1 — 0..\* | Livraison | a planifié |
| Utilisateur | 1 — 0..\* | HistoriqueLivraison | auteur |
| Livraison | 1 — 0..1 | BonLivraison | document de la livraison |
| Utilisateur | 1 — 0..\* | BonLivraison | a émis |
| Utilisateur | 0..1 — 0..\* | BonLivraison | a confirmé la réception |
| LigneCommande | 1 — 0..\* | LigneBonLivraison | est livrée par |
| Article | 1 — 0..\* | LigneBonLivraison | est livré |
| Article | 1 — 0..\* | MouvementStock | historique du stock |
| Commande | 0..1 — 0..\* | MouvementStock | sortie due à la commande |
| AchatFournisseur | 0..1 — 0..\* | MouvementStock | entrée due à la réception |
| Fournisseur | 0..1 — 0..\* | MouvementStock | fournisseur de l'entrée |
| Utilisateur | 0..1 — 0..\* | MouvementStock | auteur |
| Fournisseur | 1 — 0..\* | AchatFournisseur | livre |
| Utilisateur | 1 — 0..\* | AchatFournisseur | a réceptionné |
| Article | 1 — 0..\* | DetailAchat | est reçu |
| Fournisseur | 1 — 0..\* | PaiementFournisseur | est payé |
| AchatFournisseur | 0..1 — 0..\* | PaiementFournisseur | règle (vide = avance) |
| Utilisateur | 1 — 0..\* | PaiementFournisseur | a saisi |

> **Copies figées, sans association :** `Facture` (client, adresse), `LigneFacture`
> (désignation, prix) et `BonLivraison` (client, téléphone, adresse) recopient les données au
> moment de l'émission. Le document ne change plus si la fiche client ou article est modifiée.
> Sur le diagramme, ce sont de simples attributs, sans lien vers `Client` ni `Article`.

## A.3 Diagramme du modèle métier

```mermaid
classDiagram
    direction LR

    %% ---------- Sécurité et paramètres
    class Role {
        +string CodeRole
        +string Libelle
        +bool Interne
    }
    class Utilisateur {
        +int IdUtilisateur
        +string Nom
        +string Prenom
        +string Email
        +string MotDePasseHash
        +string MotDePasseSel
        +int Iterations
        +bool Actif
        +bool DoitChangerMotDePasse
        +DateTime DateCreation
        +DateTime? DerniereConnexion
    }
    class ParametreValidation {
        +string Cle
        +decimal Valeur
        +string Description
        +DateTime DateModification
    }

    %% ---------- Ventes
    class Client {
        +int CodeClient
        +string Nom
        +string Prenom
        +string Adresse
        +string Telephone
        +string Email
        +string NomComplet()
    }
    class Categorie {
        +int CodeCategorie
        +string Designation
    }
    class Article {
        +int CodeArticle
        +string Designation
        +decimal PrixUnitaire
        +int StockActuel
        +int SeuilMinimum
        +decimal TauxTVA
        +bool EstSousSeuil()
    }
    class Commande {
        +int NumeroCommande
        +DateTime DateCommande
        +string AdresseLivraison
        +string Statut
        +string Origine
        +DateTime? DateValidation
        +string MotifRefus
        +decimal RemisePourcent
        +string AnnulationStatut
        +DateTime? AnnulationDemandeLe
        +string AnnulationMotif
        +string AnnulationReponse
    }
    class LigneCommande {
        +int Quantite
        +decimal PrixUnitaire
        +decimal SousTotal()
    }
    class HistoriqueStatutCommande {
        +int IdHistorique
        +string AncienStatut
        +string NouveauStatut
        +DateTime DateChangement
        +string Motif
    }

    %% ---------- Facturation
    class Facture {
        +int NumeroFacture
        +string CodeFacture
        +DateTime DateFacture
        +DateTime DateCommande
        +string NomClient
        +string PrenomClient
        +string AdresseClient
        +string TelephoneClient
        +string EmailClient
        +string AdresseLivraison
        +decimal TotalHT
        +decimal TotalTVA
        +decimal TimbreFiscal
        +decimal TotalTTC
        +decimal RemisePourcent
        +decimal MontantRemise
        +string StatutPaiement
    }
    class LigneFacture {
        +int IdLigneFacture
        +int CodeArticle
        +string Designation
        +decimal PrixUnitaireHT
        +int Quantite
        +decimal TauxTVA
        +decimal MontantHT
        +decimal MontantTVA
        +decimal MontantTTC
    }
    class Paiement {
        +int IdPaiement
        +decimal Montant
        +DateTime DatePaiement
        +string Mode
        +string Reference
        +bool Annule
        +string MotifAnnulation
    }

    %% ---------- Logistique
    class Livraison {
        +int IdLivraison
        +string AdresseLivraison
        +DateTime DatePlanifiee
        +string Statut
        +string Commentaire
        +DateTime? DateLivraison
        +DateTime DateCreation
    }
    class HistoriqueLivraison {
        +int IdHistorique
        +string AncienStatut
        +string NouveauStatut
        +DateTime DateChangement
        +string Commentaire
    }
    class BonLivraison {
        +int IdBonLivraison
        +string NumeroBon
        +DateTime DateEmission
        +string NomClient
        +string TelephoneClient
        +string AdresseLivraison
        +string Statut
        +DateTime? DateReception
        +string NomRecepteur
        +string CommentaireReception
        +string ModeConfirmation
        +bool EstReceptionne()
    }
    class LigneBonLivraison {
        +int IdLigne
        +string Designation
        +int QuantitePrevue
        +int? QuantiteLivree
    }

    %% ---------- Stock et achats
    class Fournisseur {
        +int IdFournisseur
        +string Nom
        +string Email
        +string Telephone
        +string Adresse
        +bool Actif
        +DateTime DateCreation
    }
    class MouvementStock {
        +int IdMouvement
        +DateTime DateMouvement
        +string TypeMouvement
        +int Quantite
        +int StockApres
        +string Motif
    }
    class AchatFournisseur {
        +int IdAchat
        +string NumeroBonLivraison
        +DateTime DateAchat
        +decimal MontantTotal
        +string Statut
        +bool Annule
        +string MotifAnnulation
        +DateTime? DateAnnulation
    }
    class DetailAchat {
        +int IdDetailAchat
        +int Quantite
        +decimal PrixAchatUnitaire
    }
    class PaiementFournisseur {
        +int IdPaiementFournisseur
        +decimal Montant
        +DateTime DatePaiement
        +string Mode
        +string Reference
        +bool Annule
        +string MotifAnnulation
        +DateTime? DateAnnulation
    }

    %% ---------- Associations : sécurité
    Role "1" --> "0..*" Utilisateur : a pour rôle
    Utilisateur "0..1" -- "0..1" Client : compte de connexion
    Utilisateur "0..1" --> "0..*" ParametreValidation : a modifié

    %% ---------- Associations : ventes
    Categorie "1" --> "0..*" Article : classe
    Fournisseur "0..1" --> "0..*" Article : fournisseur principal
    Client "1" --> "0..*" Commande : passe
    Utilisateur "0..1" --> "0..*" Commande : a créé
    Utilisateur "0..1" --> "0..*" Commande : a validé
    Commande "1" *-- "1..*" LigneCommande : contient
    Article "1" --> "0..*" LigneCommande : est commandé
    Commande "1" *-- "1..*" HistoriqueStatutCommande : historique
    Utilisateur "0..1" --> "0..*" HistoriqueStatutCommande : auteur

    %% ---------- Associations : facturation
    Commande "1" --> "0..1" Facture : est facturée par
    Facture "1" *-- "1..*" LigneFacture : contient
    Facture "1" --> "0..*" Paiement : est réglée par
    Utilisateur "1" --> "0..*" Paiement : a saisi

    %% ---------- Associations : logistique
    Commande "1" --> "0..*" Livraison : est livrée par
    Utilisateur "1" --> "0..*" Livraison : livreur
    Utilisateur "1" --> "0..*" Livraison : a planifié
    Livraison "1" *-- "1..*" HistoriqueLivraison : historique
    Utilisateur "1" --> "0..*" HistoriqueLivraison : auteur
    Livraison "1" --> "0..1" BonLivraison : document
    Utilisateur "1" --> "0..*" BonLivraison : a émis
    Utilisateur "0..1" --> "0..*" BonLivraison : a confirmé
    BonLivraison "1" *-- "1..*" LigneBonLivraison : contient
    LigneCommande "1" --> "0..*" LigneBonLivraison : est livrée par
    Article "1" --> "0..*" LigneBonLivraison : est livré

    %% ---------- Associations : stock et achats
    Article "1" --> "0..*" MouvementStock : historique
    Commande "0..1" --> "0..*" MouvementStock : sortie
    AchatFournisseur "0..1" --> "0..*" MouvementStock : entrée
    Fournisseur "0..1" --> "0..*" MouvementStock : fournit
    Utilisateur "0..1" --> "0..*" MouvementStock : auteur
    Fournisseur "1" --> "0..*" AchatFournisseur : livre
    Utilisateur "1" --> "0..*" AchatFournisseur : a réceptionné
    AchatFournisseur "1" *-- "1..*" DetailAchat : contient
    Article "1" --> "0..*" DetailAchat : est reçu
    Fournisseur "1" --> "0..*" PaiementFournisseur : est payé
    AchatFournisseur "0..1" --> "0..*" PaiementFournisseur : règle
    Utilisateur "1" --> "0..*" PaiementFournisseur : a saisi
```

## A.4 Énumérations

Les statuts sont stockés en texte, limités par une contrainte `CHECK` en base, et regroupés
en constantes dans [Models/StatutCommande.cs](Models/StatutCommande.cs).

```mermaid
classDiagram
    direction LR
    class StatutCommande {
        <<enumeration>>
        EN_ATTENTE_VALIDATION
        VALIDEE
        REFUSEE
        EN_PREPARATION
        PRETE
        EN_COURS_LIVRAISON
        LIVREE
        ANNULEE
    }
    class OrigineCommande {
        <<enumeration>>
        COMMERCIAL
        CLIENT
    }
    class StatutAnnulation {
        <<enumeration>>
        DEMANDEE
        ACCEPTEE
        REFUSEE
    }
    class StatutLivraison {
        <<enumeration>>
        PLANIFIEE
        EN_COURS
        LIVREE
        ECHEC
        RETOURNEE
    }
    class StatutBonLivraison {
        <<enumeration>>
        EMIS
        RECEPTIONNE
        NON_LIVRE
    }
    class ModeConfirmationBon {
        <<enumeration>>
        SIGNATURE
        ELECTRONIQUE
    }
    class StatutPaiementFacture {
        <<enumeration>>
        NON_PAYEE
        PARTIELLEMENT_PAYEE
        PAYEE
    }
    class StatutPaiementAchat {
        <<enumeration>>
        NON_PAYE
        PARTIELLEMENT_PAYE
        PAYE
    }
    class ModePaiement {
        <<enumeration>>
        ESPECES
        VIREMENT
        CHEQUE
        CARTE
    }
    class TypeMouvementStock {
        <<enumeration>>
        ENTREE
        SORTIE
        AJUSTEMENT
    }
    class CodesRole {
        <<enumeration>>
        ADMIN
        COMMERCIAL
        RESPONSABLE_STOCK
        RESPONSABLE_LOGISTIQUE
        LIVREUR
        COMPTABLE
        CLIENT
    }

    Commande ..> StatutCommande : Statut
    Commande ..> OrigineCommande : Origine
    Commande ..> StatutAnnulation : AnnulationStatut
    Livraison ..> StatutLivraison : Statut
    BonLivraison ..> StatutBonLivraison : Statut
    BonLivraison ..> ModeConfirmationBon : ModeConfirmation
    Facture ..> StatutPaiementFacture : StatutPaiement
    AchatFournisseur ..> StatutPaiementAchat : Statut
    Paiement ..> ModePaiement : Mode
    PaiementFournisseur ..> ModePaiement : Mode
    MouvementStock ..> TypeMouvementStock : TypeMouvement
    Role ..> CodesRole : CodeRole
```

> `CARTE` n'est autorisé que pour les paiements clients (`Paiement`), pas pour
> `PaiementFournisseur`.

---

# Partie B — Architecture applicative

## B.1 Les couches

| Couche (projet) | Rôle | Classes principales |
|---|---|---|
| **GestionCommande** (WinForms) | Écrans et impression | `ShellForm`, `ListeCommandesForm`, `LivraisonsForm`… ; `Theme`, `Ui`, `Composants` |
| **Views** (WinForms) | Fenêtres de sélection | `SelectionClientForm`, `SelectionArticleForm` |
| **Controllers** | Règles métier, droits, transactions | `CommandeController`, `LivraisonController`… ; `Autorisation`, `Session` |
| **DataAccess** | Accès SQL Server par EF6 | `GestionCommandeEntities : DbContext`, `ContexteFactory` |
| **Models** | Entités, DTO, statuts | les 21 entités, `CommandeResume`, `LivraisonResume`… |

Sens des dépendances : **Écrans → Contrôleurs → DataAccess → Models**. Un écran n'accède
jamais directement à la base : il passe toujours par un contrôleur, qui vérifie le droit
(`Autorisation.Exiger`) puis ouvre un contexte court (`ContexteFactory.Creer()`).

## B.2 Diagramme des couches et de la sécurité

```mermaid
classDiagram
    direction TB

    class Form {
        <<System.Windows.Forms>>
    }
    class ShellForm {
        +OuvrirPage(titre, page)
    }
    class ListeCommandesForm
    class LivraisonsForm
    class BonsLivraisonForm

    class CommandeController {
        +Creer(codeClient, adresse, lignes) ResultatCommande
        +Valider(numeroCommande)
        +Refuser(numeroCommande, motif)
        +Annuler(numeroCommande, motif)
        +DemanderAnnulation(numeroCommande, motif)
        +GetCommandes(du, au, statut) List~CommandeResume~
    }
    class LivraisonController {
        +Planifier(...)
        +ConfirmerAvecReception(idLivraison, nom, commentaire)
        +GetLivraisons(du, au, statut) List~LivraisonResume~
        ~Tracer(...)$
    }
    class BonLivraisonController {
        +Generer(idLivraison)
        +ConfirmerReceptionClient(idBon, commentaire)
        +Rechercher(...) List~BonLivraisonResume~
    }
    class ParametreController {
        +GetAll() List~ParametreValidation~
        +Modifier(cle, valeur)
        ~Lire(ctx, cle, defaut)$ decimal
    }
    class AuthController {
        +Connecter(email, motDePasse) UtilisateurConnecte
        +Deconnecter()
        +ChangerMotDePasse(ancien, nouveau, confirmation)
    }

    class Autorisation {
        <<static>>
        +Exiger(permission)$
        +ExigerUneDe(permissions)$
        +Peut(permission)$ bool
    }
    class Permission {
        <<enumeration>>
    }
    class Session {
        <<static>>
        +Utilisateur$ UtilisateurConnecte
        +EstConnecte$ bool
    }
    class UtilisateurConnecte {
        +int IdUtilisateur
        +string Nom
        +string Prenom
        +string Email
        +string CodeRole
        +int? CodeClient
        +string NomComplet
    }
    class MotDePasse {
        <<static>>
        PBKDF2-SHA256
    }

    class WorkflowCommande {
        <<static>>
        +EstAutorisee(ancien, nouveau)$ bool
        +Suivants(statut)$ IEnumerable~string~
        ~ChangerStatut(...)$
    }
    class StockOperations {
        <<static internal>>
        ~AppliquerVariation(...)$
        ~DefinirStock(...)$
        ~Tracer(...)$ MouvementStock
    }
    class BonLivraisonOperations {
        <<static internal>>
        +Emettre(ctx, livraison)$
        +ConfirmerReception(...)$
        +MarquerNonLivre(ctx, idLivraison)$
    }
    class Verification {
        <<static internal>>
        ~Requis(valeur, libelle, longueurMax)$ string
        ~Facultatif(valeur, libelle, longueurMax)$ string
    }
    class ContexteExtensions {
        <<static internal>>
        ~Sauvegarder(ctx)$
    }

    class ContexteFactory {
        <<static>>
        +Creer()$ GestionCommandeEntities
    }
    class DbContext {
        <<EntityFramework>>
    }
    class GestionCommandeEntities {
        +DbSet~Commande~ Commandes
        +DbSet~Livraison~ Livraisons
        +DbSet~BonLivraison~ BonLivraisons
    }

    Form <|-- ShellForm
    Form <|-- ListeCommandesForm
    Form <|-- LivraisonsForm
    Form <|-- BonsLivraisonForm
    ShellForm o-- "0..1" Form : page courante

    ListeCommandesForm ..> CommandeController : utilise
    LivraisonsForm ..> LivraisonController : utilise
    LivraisonsForm ..> BonLivraisonController : utilise
    BonsLivraisonForm ..> BonLivraisonController : utilise
    ShellForm ..> AuthController : déconnexion

    CommandeController ..> Autorisation : vérifie les droits
    LivraisonController ..> Autorisation
    BonLivraisonController ..> Autorisation
    Autorisation ..> Session : rôle connecté
    Autorisation ..> Permission
    Session --> "0..1" UtilisateurConnecte : utilisateur
    AuthController ..> Session : ouvre / ferme
    AuthController ..> MotDePasse : vérifie

    CommandeController ..> WorkflowCommande : transitions
    CommandeController ..> StockOperations : retrait / remise en stock
    CommandeController ..> ParametreController : seuils (Lire)
    LivraisonController ..> WorkflowCommande
    LivraisonController ..> BonLivraisonOperations : émet le bon
    LivraisonController ..> CommandeController : EstFacturee
    BonLivraisonController ..> BonLivraisonOperations
    BonLivraisonController ..> LivraisonController : Tracer
    BonLivraisonOperations ..> LivraisonController : Tracer
    CommandeController ..> Verification : contrôles de saisie

    CommandeController ..> ContexteFactory : ouvre un contexte
    LivraisonController ..> ContexteFactory
    BonLivraisonController ..> ContexteFactory
    ParametreController ..> ContexteFactory
    ContexteFactory ..> GestionCommandeEntities : crée
    DbContext <|-- GestionCommandeEntities
    ContexteExtensions ..> GestionCommandeEntities : SaveChanges + doublons
```

> Le diagramme montre quatre écrans et cinq contrôleurs pour rester lisible. La liste complète
> des écrans et des contrôleurs qu'ils utilisent est au § B.4.

## B.3 Hiérarchie des exceptions

Toutes les erreurs métier héritent de `BusinessException`. `Ui.Erreur` affiche leur message
tel quel (avertissement) ; toute autre exception est traitée comme une panne technique.

```mermaid
classDiagram
    direction TB
    class Exception {
        <<System>>
    }
    class BusinessException
    class AccesRefuseException
    class DonneeInvalideException
    class DoublonException
    class EntiteIntrouvableException
    class StockInsuffisantException
    class TransitionInvalideException

    Exception <|-- BusinessException
    BusinessException <|-- AccesRefuseException
    BusinessException <|-- DonneeInvalideException
    BusinessException <|-- DoublonException
    BusinessException <|-- EntiteIntrouvableException
    BusinessException <|-- StockInsuffisantException
    BusinessException <|-- TransitionInvalideException
```

| Exception | Levée quand |
|---|---|
| `AccesRefuseException` | Le rôle connecté n'a pas la permission (`Autorisation.Exiger`) ou sort de son périmètre |
| `DonneeInvalideException` | Saisie incorrecte (champ obligatoire, format, longueur) |
| `DoublonException` | Valeur unique déjà utilisée (SQL 2627 / 2601, traduite par `ContexteExtensions.Sauvegarder()`) |
| `EntiteIntrouvableException` | L'élément demandé n'existe pas (ou plus) |
| `StockInsuffisantException` | Quantité demandée supérieure au stock disponible |
| `TransitionInvalideException` | Changement de statut interdit par `WorkflowCommande` |

## B.4 Écrans → contrôleurs utilisés

Chaque écran hérite de `System.Windows.Forms.Form` et **dépend** des contrôleurs ci-dessous.

| Écran (classe) | Contrôleurs utilisés |
|---|---|
| `AccueilForm`, `ChangerMotDePasseForm`, `ShellForm` | `AuthController` |
| `ListeCommandesForm` | `CommandeController`, `FactureController` |
| `CommandeForm` | `CommandeController`, `ClientController`, `FactureController` |
| `ModifierCommandeForm`, `AjoutLigneCommandeForm`, `CommandeDetailForm` | `CommandeController` |
| `ValidationCommandesForm`, `DemandesAnnulationForm` | `CommandeController` |
| `GestionClientForm` | `ClientController`, `CommandeController` |
| `GestionArticleForm` | `ArticleController`, `CategorieController`, `FournisseurController` |
| `GestionStockForm`, `HistoriqueStockForm` | `StockController`, `ArticleController` |
| `PreparationForm` | `CommandeController`, `StockController` |
| `FournisseursForm` (+ `FournisseurDialog`, `FicheFournisseurForm`) | `FournisseurController`, `AchatController` |
| `AchatsForm` (+ `ReceptionForm`) | `AchatController`, `ArticleController`, `FournisseurController` |
| `LivraisonsForm` (+ `PlanificationDialog`) | `LivraisonController`, `BonLivraisonController` |
| `MesLivraisonsForm` | `LivraisonController`, `BonLivraisonController` |
| `BonsLivraisonForm`, `BonLivraisonDetailForm` (+ `ReceptionDialog`), `BonLivraisonImpression` | `BonLivraisonController` |
| `ComptabiliteForm` (+ `PaiementsFactureForm`) | `FactureController`, `CommandeController` |
| `ListeFacturesForm` | `FactureController` |
| `EspaceClientForm` | `CommandeController`, `FactureController`, `BonLivraisonController` |
| `TableauDeBordForm` | `StatistiquesController` |
| `TableauRoleForm` | `CommandeController`, `LivraisonController`, `StockController`, `AchatController`, `FactureController`, `StatistiquesController` |
| `UtilisateursForm` (+ `CompteInterneDialog`) | `UtilisateurController` |
| `ParametresForm` | `ParametreController`, `UtilisateurController` |
| `ProfilForm` | aucun directement (ouvre `ChangerMotDePasseForm`) |
| `SelectionClientForm` / `SelectionArticleForm` (projet Views) | `ClientController` / `ArticleController` |

Classes utilitaires d'interface (statiques, sans héritage) : `Theme` (couleurs, polices, style
des grilles et des pastilles de statut), `Ui` (messages, colonnes de grille, formats),
`Composants` (cartes, barres d'actions, icônes, incorporation des pages dans `ShellForm`).
`FactureImpression` et `BonLivraisonImpression` implémentent `IDisposable` et produisent les
documents imprimés et PDF.

## B.5 Contrôleurs → entités manipulées

| Contrôleur | Entités lues ou écrites | Classes internes appelées |
|---|---|---|
| `AuthController` | Utilisateur, Client | `MotDePasse`, `Session`, `Verification` |
| `UtilisateurController` | Utilisateur | `MotDePasse`, `Verification` |
| `ParametreController` | ParametreValidation | — |
| `ClientController` | Client, Commande, Utilisateur | `Verification` |
| `CategorieController` | Categorie | — |
| `ArticleController` | Article, Categorie, Fournisseur, LigneCommande, DetailAchat, MouvementStock | `Verification` |
| `CommandeController` | Commande, LigneCommande, HistoriqueStatutCommande, Article, Client, Facture, Utilisateur | `WorkflowCommande`, `StockOperations`, `ParametreController.Lire`, `Verification` |
| `FactureController` | Facture, Paiement, Commande | `ParametresApplication`, `Verification` |
| `LivraisonController` | Livraison, HistoriqueLivraison, BonLivraison, Commande, LigneCommande, Utilisateur | `WorkflowCommande`, `StockOperations`, `BonLivraisonOperations`, `Verification` |
| `BonLivraisonController` | BonLivraison, LigneBonLivraison, Livraison | `BonLivraisonOperations`, `LivraisonController.Tracer`, `Verification` |
| `StockController` | Article, MouvementStock | `StockOperations`, `Verification` |
| `FournisseurController` | Fournisseur | `Verification` |
| `AchatController` | AchatFournisseur, DetailAchat, PaiementFournisseur, Article, Fournisseur | `StockOperations`, `Verification` |
| `StatistiquesController` | Commande, Facture, Livraison, Article (lecture) | — |

Tous les contrôleurs vérifient les droits avec `Autorisation` et ouvrent leurs contextes avec
`ContexteFactory`, sauf `AuthController.Connecter`, qui intervient avant toute session.

---

## Conseils pour le diagramme final

1. **Un diagramme par partie.** Le modèle métier (A.3) et l'architecture (B.2) ne se mélangent
   pas : le premier décrit les données, le second l'organisation du code.
2. **Utilisateur est relié à presque tout.** Pour garder le diagramme lisible, placez-le au
   centre, ou montrez seulement les rôles principaux (« a créé », « livreur », « a saisi ») et
   renvoyez au tableau A.2 pour le reste.
3. **Les compositions** (losange plein) sont toujours du côté du « tout » : Commande,
   Facture, Livraison, BonLivraison, AchatFournisseur.
4. **Les classes d'association** `LigneCommande` et `DetailAchat` se dessinent en UML avec une
   ligne pointillée attachée à l'association Commande—Article (ou AchatFournisseur—Article).
5. **Les DTO** de `Models/Dto` (`CommandeResume`, `LivraisonResume`, `BonLivraisonResume`…) sont
   des vues de lecture calculées par les contrôleurs. Ils ne font pas partie du modèle métier
   et n'ont pas besoin de figurer dans le diagramme.
