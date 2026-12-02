# Relations entre les tables — base pour le diagramme de classes

Ce document décrit les **21 tables** de la base `GestionCommande`, leurs attributs et les
**39 relations** (clés étrangères), avec leurs cardinalités. Il se termine par le diagramme
de classes complet en Mermaid. Le diagramme s'affiche directement sur GitHub et dans VS Code
avec l'extension *Markdown Preview Mermaid Support*. On peut aussi le coller dans
<https://mermaid.live> pour l'exporter en PNG ou SVG.

Les classes C# générées par Entity Framework (`Models/*.cs`) portent le même nom que les tables.

**Notation.** `PK` clé primaire · `FK` clé étrangère · `UQ` valeur unique · `?` valeur facultative (NULL).
Cardinalités : `1` exactement un · `0..1` zéro ou un · `0..*` zéro ou plusieurs · `1..*` au moins un.

---

## 1. Les tables par domaine

### Sécurité et paramètres

| Table | Attributs |
|---|---|
| **Role** | `CodeRole` PK, `Libelle`, `Interne` (bool) |
| **Utilisateur** | `IdUtilisateur` PK, `Nom`, `Prenom`, `Email` UQ, `MotDePasseHash`, `MotDePasseSel`, `Iterations`, `CodeRole` FK, `Actif`, `DoitChangerMotDePasse`, `DateCreation`, `DerniereConnexion?` |
| **ParametreValidation** | `Cle` PK, `Valeur`, `Description`, `DateModification`, `ModifieParUtilisateurId?` FK |

### Ventes

| Table | Attributs |
|---|---|
| **Client** | `CodeClient` PK, `Nom`, `Prenom`, `Adresse`, `Telephone`, `Email` UQ, `UtilisateurId?` FK UQ |
| **Categorie** | `CodeCategorie` PK, `Designation` |
| **Article** | `CodeArticle` PK, `Designation`, `PrixUnitaire`, `CodeCategorie` FK, `StockActuel`, `SeuilMinimum`, `TauxTVA`, `FournisseurId?` FK |
| **Commande** | `NumeroCommande` PK, `CodeClient` FK, `DateCommande`, `AdresseLivraison`, `Statut`, `Origine`, `CreeParUtilisateurId?` FK, `ValideParUtilisateurId?` FK, `DateValidation?`, `MotifRefus?`, `RemisePourcent` |
| **LigneCommande** | `NumeroCommande` PK FK, `CodeArticle` PK FK, `Quantite`, `PrixUnitaire` |
| **HistoriqueStatutCommande** | `IdHistorique` PK, `NumeroCommande` FK, `AncienStatut?`, `NouveauStatut`, `DateChangement`, `IdUtilisateur?` FK, `Motif?` |

### Facturation

| Table | Attributs |
|---|---|
| **Facture** | `NumeroFacture` PK, `CodeFacture` (calculé : FAC-AAAA-00001), `DateFacture`, `NumeroCommande` FK UQ, `DateCommande`, `CodeClient`, `NomClient`, `PrenomClient`, `AdresseClient`, `TelephoneClient`, `EmailClient`, `AdresseLivraison`, `TotalHT`, `TotalTVA`, `TimbreFiscal`, `TotalTTC`, `RemisePourcent`, `MontantRemise`, `StatutPaiement` |
| **LigneFacture** | `IdLigneFacture` PK, `NumeroFacture` FK, `CodeArticle`, `Designation`, `PrixUnitaireHT`, `Quantite`, `TauxTVA`, `MontantHT`, `MontantTVA`, `MontantTTC` |
| **Paiement** | `IdPaiement` PK, `NumeroFacture` FK, `Montant`, `DatePaiement`, `Mode`, `Reference?`, `Annule`, `MotifAnnulation?`, `CreeParUtilisateurId` FK |

### Logistique

| Table | Attributs |
|---|---|
| **Livraison** | `IdLivraison` PK, `NumeroCommande` FK, `IdLivreur` FK, `AdresseLivraison`, `DatePlanifiee`, `Statut`, `Commentaire?`, `DateLivraison?`, `DateCreation`, `CreeParUtilisateurId` FK |
| **HistoriqueLivraison** | `IdHistorique` PK, `IdLivraison` FK, `AncienStatut?`, `NouveauStatut`, `DateChangement`, `IdUtilisateur` FK, `Commentaire?` |
| **BonLivraison** | `IdBonLivraison` PK, `NumeroBon` (calculé BL-AAAA-NNNNN, unique), `IdLivraison` FK (unique), `DateEmission`, `NomClient`, `TelephoneClient?`, `AdresseLivraison`, `Statut`, `EmisParUtilisateurId` FK, `DateReception?`, `NomRecepteur?`, `CommentaireReception?`, `ModeConfirmation?`, `ConfirmeParUtilisateurId?` FK |
| **LigneBonLivraison** | `IdLigne` PK, `IdBonLivraison` FK, `NumeroCommande` + `CodeArticle` FK composée → LigneCommande, `CodeArticle` FK → Article, `Designation`, `QuantitePrevue`, `QuantiteLivree?` |

### Stock et achats

| Table | Attributs |
|---|---|
| **MouvementStock** | `IdMouvement` PK, `CodeArticle` FK, `DateMouvement`, `TypeMouvement`, `Quantite`, `StockApres`, `NumeroCommande?` FK, `Motif?`, `IdUtilisateur?` FK, `FournisseurId?` FK, `AchatId?` FK |
| **Fournisseur** | `IdFournisseur` PK, `Nom`, `Email?` UQ, `Telephone?`, `Adresse?`, `Actif`, `DateCreation` |
| **AchatFournisseur** | `IdAchat` PK, `IdFournisseur` FK, `NumeroBonLivraison` (UQ par fournisseur, hors achats annulés), `DateAchat`, `MontantTotal`, `Statut`, `Annule`, `MotifAnnulation?`, `DateAnnulation?`, `CreeParUtilisateurId` FK |
| **DetailAchat** | `IdDetailAchat` PK, `IdAchat` FK, `CodeArticle` FK, `Quantite`, `PrixAchatUnitaire` |
| **PaiementFournisseur** | `IdPaiementFournisseur` PK, `IdFournisseur` FK, `IdAchat?` FK (NULL = avance), `Montant`, `DatePaiement`, `Mode`, `Reference?`, `Annule`, `MotifAnnulation?`, `DateAnnulation?`, `CreeParUtilisateurId` FK |

---

## 2. Les 39 relations

Lecture : « côté A — cardinalité côté A … cardinalité côté B — côté B ».
Exemple : *Client 1 — 0..\* Commande* signifie qu'un client a 0 ou plusieurs commandes, et
qu'une commande appartient à exactement un client.

### Sécurité et paramètres

| # | Relation | Cardinalité | Clé étrangère | Sens métier |
|---|---|---|---|---|
| 1 | Role → Utilisateur | 1 — 0..\* | `Utilisateur.CodeRole` | Chaque utilisateur a un rôle |
| 2 | Utilisateur → Client | 0..1 — 0..1 | `Client.UtilisateurId` (unique si renseigné) | Compte de connexion d'un client |
| 3 | Utilisateur → ParametreValidation | 0..1 — 0..\* | `ParametreValidation.ModifieParUtilisateurId` | Dernier admin qui a modifié un seuil |

### Ventes

| # | Relation | Cardinalité | Clé étrangère | Sens métier |
|---|---|---|---|---|
| 4 | Categorie → Article | 1 — 0..\* | `Article.CodeCategorie` | Catégorie du produit |
| 5 | Fournisseur → Article | 0..1 — 0..\* | `Article.FournisseurId` | Fournisseur principal du produit |
| 6 | Client → Commande | 1 — 0..\* | `Commande.CodeClient` | Le client passe des commandes |
| 7 | Utilisateur → Commande | 0..1 — 0..\* | `Commande.CreeParUtilisateurId` | Auteur de la commande (commercial ou client) |
| 8 | Utilisateur → Commande | 0..1 — 0..\* | `Commande.ValideParUtilisateurId` | Personne qui a validé ou refusé |
| 9 | Commande → LigneCommande | 1 — 1..\* | `LigneCommande.NumeroCommande` | **Composition** : les lignes n'existent pas sans la commande |
| 10 | Article → LigneCommande | 1 — 0..\* | `LigneCommande.CodeArticle` | Produit commandé |
| 11 | Commande → HistoriqueStatutCommande | 1 — 1..\* | `HistoriqueStatutCommande.NumeroCommande` | **Composition** : chaque changement de statut |
| 12 | Utilisateur → HistoriqueStatutCommande | 0..1 — 0..\* | `HistoriqueStatutCommande.IdUtilisateur` | Auteur du changement (NULL = automatique) |

> **LigneCommande** est une *classe d'association* entre Commande et Article (relation n—n
> qui porte `Quantite` et `PrixUnitaire`). Sa clé primaire composée empêche d'avoir deux fois
> le même produit dans une commande.

### Facturation

| # | Relation | Cardinalité | Clé étrangère | Sens métier |
|---|---|---|---|---|
| 13 | Commande → Facture | 1 — 0..1 | `Facture.NumeroCommande` (unique) | Une commande a au plus une facture |
| 14 | Facture → LigneFacture | 1 — 1..\* | `LigneFacture.NumeroFacture` | **Composition** |
| 15 | Facture → Paiement | 1 — 0..\* | `Paiement.NumeroFacture` | Paiements partiels ou complets |
| 16 | Utilisateur → Paiement | 1 — 0..\* | `Paiement.CreeParUtilisateurId` | Comptable qui a saisi le paiement |

> `Facture.CodeClient` et `LigneFacture.CodeArticle` n'ont **pas** de clé étrangère : la
> facture est une **copie figée** (nom, adresse, désignation et prix au jour de la facture).
> Sur le diagramme, ce sont de simples attributs, sans lien vers Client ni Article.

### Logistique

| # | Relation | Cardinalité | Clé étrangère | Sens métier |
|---|---|---|---|---|
| 17 | Commande → Livraison | 1 — 0..\* | `Livraison.NumeroCommande` | Plusieurs tentatives possibles après un échec |
| 18 | Utilisateur → Livraison | 1 — 0..\* | `Livraison.IdLivreur` | Livreur affecté |
| 19 | Utilisateur → Livraison | 1 — 0..\* | `Livraison.CreeParUtilisateurId` | Responsable logistique qui a planifié |
| 20 | Livraison → HistoriqueLivraison | 1 — 1..\* | `HistoriqueLivraison.IdLivraison` | **Composition** |
| 21 | Utilisateur → HistoriqueLivraison | 1 — 0..\* | `HistoriqueLivraison.IdUtilisateur` | Auteur du changement |
| 34 | Livraison → BonLivraison | 1 — 0..1 | `BonLivraison.IdLivraison` (unique) | Au plus un bon par livraison (émis à la planification) |
| 35 | Utilisateur → BonLivraison | 1 — 0..\* | `BonLivraison.EmisParUtilisateurId` | Responsable logistique qui a émis le bon |
| 36 | Utilisateur → BonLivraison | 0..1 — 0..\* | `BonLivraison.ConfirmeParUtilisateurId` | Livreur (signature papier) ou client (confirmation électronique) |
| 37 | BonLivraison → LigneBonLivraison | 1 — 1..\* | `LigneBonLivraison.IdBonLivraison` | **Composition** |
| 38 | LigneCommande → LigneBonLivraison | 1 — 0..\* | `LigneBonLivraison.(NumeroCommande, CodeArticle)` | L'article livré appartient à la commande |
| 39 | Article → LigneBonLivraison | 1 — 0..\* | `LigneBonLivraison.CodeArticle` | Produit livré |

> **BonLivraison** : `NomClient`, `TelephoneClient`, `AdresseLivraison` et `LigneBonLivraison.Designation`
> sont des copies figées à l'émission (le document ne change pas si la fiche change). Contraintes :
> `QuantitePrevue > 0`, `0 ≤ QuantiteLivree ≤ QuantitePrevue`, un bon `RECEPTIONNE` a une date, un
> réceptionnaire et un mode de confirmation. EF6 voit la relation 34 comme 1 — 0..\* (il ne gère pas
> l'unicité d'une clé étrangère) : `Livraison.BonLivraisons` contient donc au plus un élément.

### Stock et achats

| # | Relation | Cardinalité | Clé étrangère | Sens métier |
|---|---|---|---|---|
| 22 | Article → MouvementStock | 1 — 0..\* | `MouvementStock.CodeArticle` | Historique des entrées et sorties |
| 23 | Commande → MouvementStock | 0..1 — 0..\* | `MouvementStock.NumeroCommande` | Sortie due à une commande |
| 24 | AchatFournisseur → MouvementStock | 0..1 — 0..\* | `MouvementStock.AchatId` | Entrée due à une réception |
| 25 | Fournisseur → MouvementStock | 0..1 — 0..\* | `MouvementStock.FournisseurId` | Fournisseur de l'entrée |
| 26 | Utilisateur → MouvementStock | 0..1 — 0..\* | `MouvementStock.IdUtilisateur` | Auteur du mouvement |
| 27 | Fournisseur → AchatFournisseur | 1 — 0..\* | `AchatFournisseur.IdFournisseur` | Réceptions du fournisseur |
| 28 | Utilisateur → AchatFournisseur | 1 — 0..\* | `AchatFournisseur.CreeParUtilisateurId` | Responsable stock qui a réceptionné |
| 29 | AchatFournisseur → DetailAchat | 1 — 1..\* | `DetailAchat.IdAchat` | **Composition** |
| 30 | Article → DetailAchat | 1 — 0..\* | `DetailAchat.CodeArticle` | Produit reçu |
| 31 | Fournisseur → PaiementFournisseur | 1 — 0..\* | `PaiementFournisseur.IdFournisseur` | Paiements et avances |
| 32 | AchatFournisseur → PaiementFournisseur | 0..1 — 0..\* | `PaiementFournisseur.IdAchat` | Règlement d'un achat (NULL = avance) |
| 33 | Utilisateur → PaiementFournisseur | 1 — 0..\* | `PaiementFournisseur.CreeParUtilisateurId` | Comptable qui a saisi |

> **DetailAchat** est une *classe d'association* entre AchatFournisseur et Article (`Quantite`,
> `PrixAchatUnitaire`). Le **solde fournisseur** (achats − paiements) est calculé et n'apparaît
> dans aucune table.

---

## 3. Énumérations (valeurs autorisées)

Elles sont contrôlées par des contraintes CHECK en base et par des constantes dans
`Models/StatutCommande.cs`. Sur un diagramme de classes, on les représente avec le stéréotype
`<<enumeration>>`.

| Énumération | Valeurs | Utilisée par |
|---|---|---|
| Rôle | ADMIN, COMMERCIAL, RESPONSABLE_STOCK, RESPONSABLE_LOGISTIQUE, LIVREUR, COMPTABLE, CLIENT | `Role.CodeRole` |
| StatutCommande | EN_ATTENTE_VALIDATION, VALIDEE, REFUSEE, EN_PREPARATION, PRETE, EN_COURS_LIVRAISON, LIVREE, ANNULEE | `Commande.Statut`, historique |
| OrigineCommande | COMMERCIAL, CLIENT | `Commande.Origine` |
| StatutLivraison | PLANIFIEE, EN_COURS, LIVREE, ECHEC, RETOURNEE | `Livraison.Statut`, historique |
| StatutPaiementFacture | NON_PAYEE, PARTIELLEMENT_PAYEE, PAYEE | `Facture.StatutPaiement` |
| StatutPaiementAchat | NON_PAYE, PARTIELLEMENT_PAYE, PAYE | `AchatFournisseur.Statut` |
| ModePaiement | ESPECES, CHEQUE, VIREMENT, CARTE (clients uniquement) | `Paiement.Mode`, `PaiementFournisseur.Mode` |
| TypeMouvement | ENTREE, SORTIE, AJUSTEMENT | `MouvementStock.TypeMouvement` |
| StatutBonLivraison | EMIS, RECEPTIONNE, NON_LIVRE | `BonLivraison.Statut` |
| ModeConfirmationBon | SIGNATURE, ELECTRONIQUE | `BonLivraison.ModeConfirmation` |

---

## 4. Diagramme de classes (Mermaid)

```mermaid
classDiagram
    direction LR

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
    class Client {
        +int CodeClient
        +string Nom
        +string Prenom
        +string Adresse
        +string Telephone
        +string Email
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
    }
    class LigneCommande {
        +int Quantite
        +decimal PrixUnitaire
    }
    class HistoriqueStatutCommande {
        +int IdHistorique
        +string AncienStatut
        +string NouveauStatut
        +DateTime DateChangement
        +string Motif
    }
    class Facture {
        +int NumeroFacture
        +string CodeFacture
        +DateTime DateFacture
        +int CodeClient
        +string NomClient
        +string PrenomClient
        +string AdresseClient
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
    }
    class LigneBonLivraison {
        +int IdLigne
        +string Designation
        +int QuantitePrevue
        +int? QuantiteLivree
    }
    class MouvementStock {
        +int IdMouvement
        +DateTime DateMouvement
        +string TypeMouvement
        +int Quantite
        +int StockApres
        +string Motif
    }
    class Fournisseur {
        +int IdFournisseur
        +string Nom
        +string Email
        +string Telephone
        +string Adresse
        +bool Actif
        +DateTime DateCreation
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

    %% Sécurité et paramètres
    Role "1" --> "0..*" Utilisateur : attribue
    Utilisateur "0..1" -- "0..1" Client : compte de
    Utilisateur "0..1" --> "0..*" ParametreValidation : modifie

    %% Ventes
    Categorie "1" --> "0..*" Article : classe
    Fournisseur "0..1" --> "0..*" Article : fournit
    Client "1" --> "0..*" Commande : passe
    Utilisateur "0..1" --> "0..*" Commande : crée
    Utilisateur "0..1" --> "0..*" Commande : valide / refuse
    Commande "1" *-- "1..*" LigneCommande : contient
    Article "1" --> "0..*" LigneCommande : commandé dans
    Commande "1" *-- "1..*" HistoriqueStatutCommande : trace
    Utilisateur "0..1" --> "0..*" HistoriqueStatutCommande : auteur

    %% Facturation
    Commande "1" --> "0..1" Facture : facturée par
    Facture "1" *-- "1..*" LigneFacture : contient
    Facture "1" --> "0..*" Paiement : réglée par
    Utilisateur "1" --> "0..*" Paiement : saisit

    %% Logistique
    Commande "1" --> "0..*" Livraison : livrée par
    Utilisateur "1" --> "0..*" Livraison : livreur
    Utilisateur "1" --> "0..*" Livraison : planifie
    Livraison "1" *-- "1..*" HistoriqueLivraison : trace
    Utilisateur "1" --> "0..*" HistoriqueLivraison : auteur

    %% Stock et achats
    Article "1" --> "0..*" MouvementStock : historique
    Commande "0..1" --> "0..*" MouvementStock : provoque
    AchatFournisseur "0..1" --> "0..*" MouvementStock : provoque
    Fournisseur "0..1" --> "0..*" MouvementStock : origine
    Utilisateur "0..1" --> "0..*" MouvementStock : auteur
    Fournisseur "1" --> "0..*" AchatFournisseur : livre
    Utilisateur "1" --> "0..*" AchatFournisseur : réceptionne
    AchatFournisseur "1" *-- "1..*" DetailAchat : contient
    Article "1" --> "0..*" DetailAchat : reçu dans
    Fournisseur "1" --> "0..*" PaiementFournisseur : payé par
    AchatFournisseur "0..1" --> "0..*" PaiementFournisseur : réglé par
    Utilisateur "1" --> "0..*" PaiementFournisseur : saisit
    Livraison "1" --> "0..1" BonLivraison : document
    Utilisateur "1" --> "0..*" BonLivraison : émet
    Utilisateur "0..1" --> "0..*" BonLivraison : confirme
    BonLivraison "1" *-- "1..*" LigneBonLivraison : contient
    LigneCommande "1" --> "0..*" LigneBonLivraison : livrée par
    Article "1" --> "0..*" LigneBonLivraison : livré
```

### Conseils pour le diagramme final

- **Lisibilité** : `Utilisateur` est relié à presque toutes les classes (traçabilité « qui a
  fait quoi »). Pour un diagramme lisible, on peut faire **un diagramme par domaine** (Ventes,
  Facturation, Logistique, Stock et achats) et ne garder dans chacun que les liens utiles vers
  `Utilisateur`.
- **Clés étrangères** : en UML, on ne les met pas en attributs (`CodeClient`, `IdFournisseur`…).
  Ce sont les associations qui les représentent. C'est pourquoi elles n'apparaissent pas dans
  les classes ci-dessus. Seuls `Facture.CodeClient` et `LigneFacture.CodeArticle` restent, car
  ce sont des copies figées sans lien.
- **Compositions (losange plein)** : Commande ◆ LigneCommande, Commande ◆ HistoriqueStatutCommande,
  Facture ◆ LigneFacture, Livraison ◆ HistoriqueLivraison, AchatFournisseur ◆ DetailAchat,
  BonLivraison ◆ LigneBonLivraison.
