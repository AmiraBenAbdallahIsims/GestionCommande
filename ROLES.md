# Les rôles de GestionCommande ERP

Ce document présente les **7 rôles** de l'application. Pour chacun, il indique :
- ce que fait l'utilisateur ;
- les écrans et les contrôleurs qu'il utilise ;
- le code qui définit ses droits ;
- avec quels autres rôles il travaille.

- Architecture générale : [ARCHITECTURE.md](ARCHITECTURE.md)
- Tables et relations : [Database/RELATIONS.md](Database/RELATIONS.md)

---

## 1. Comment un rôle est appliqué dans le code

Un rôle passe par quatre étapes, toujours dans le même ordre :

```mermaid
flowchart LR
    T[(Table Role<br/>Utilisateur.CodeRole)] --> AC[AuthController.Connecter]
    AC --> S[Session.Utilisateur.CodeRole]
    S --> M[ShellForm.EntreesMenu<br/>menu filtré par Autorisation.Peut]
    S --> E[Contrôleurs<br/>Autorisation.Exiger]
    E --> R[Règles fines<br/>créateur, livreur affecté, client propriétaire]
```

| Étape | Fichier | Ce qui se passe |
|---|---|---|
| 1. Stockage | table `Role`, colonne `Utilisateur.CodeRole` | Chaque compte a **un seul** rôle (ADMIN, COMMERCIAL…). |
| 2. Connexion | [Controllers/AuthController.cs](Controllers/AuthController.cs) | `Connecter()` vérifie le mot de passe et remplit `Session.Utilisateur` (Id, `CodeRole` et, pour un client, `CodeClient`). |
| 3. Menu | [GestionCommande/Forms/Shell/ShellForm.cs](GestionCommande/Forms/Shell/ShellForm.cs) | `EntreesMenu()` liste tous les écrans avec leur permission. Seuls ceux que le rôle peut ouvrir s'affichent. |
| 4. Protection | [Controllers/Securite/Autorisation.cs](Controllers/Securite/Autorisation.cs) | Chaque méthode de contrôleur commence par `Autorisation.Exiger(...)`. Un bouton masqué ne suffit pas : c'est le contrôleur qui bloque. |

### La matrice des droits (le point unique)

Les permissions sont déclarées dans `enum Permission`. La table de correspondance rôle → permissions
s'appelle `Matrice` :

```csharp
// Controllers/Securite/Autorisation.cs
private static readonly Dictionary<string, HashSet<Permission>> Matrice = ...
{
    [CodesRole.Admin]      = { UtilisateursGerer, ParametresGerer, StatistiquesConsulter, ... },
    [CodesRole.Commercial] = { ClientsGerer, CommandesCreer, CommandesValider, ... },
    ...
};

public static void Exiger(Permission permission)
{
    if (!Session.EstConnecte)
        throw new AccesRefuseException("Vous devez être connecté pour effectuer cette opération.");
    if (!RoleAutorise(Session.Utilisateur.CodeRole, permission))
        throw new AccesRefuseException("Accès refusé : votre rôle (...) ne permet pas cette opération.");
}
```

### L'entrée dans le menu (même permission que dans le contrôleur)

```csharp
// GestionCommande/Forms/Shell/ShellForm.cs — EntreesMenu()
yield return E(null,     "Accueil",             () => new TableauRoleForm());   // tout le monde
yield return E("VENTES", "Commandes",           () => new ListeCommandesForm(),      Permission.CommandesConsulter);
yield return E("VENTES", "Commandes à valider", () => new ValidationCommandesForm(), Permission.CommandesValider);
yield return E("STOCK",  "Préparation",         () => new PreparationForm(),         Permission.CommandesPreparer);
...
```

### L'accueil propre au rôle

[GestionCommande/Forms/Shell/TableauRoleForm.cs](GestionCommande/Forms/Shell/TableauRoleForm.cs)
fait un `switch (Session.Utilisateur.CodeRole)`. Chaque rôle y voit ses indicateurs et sa
**liste de travail** :

| Rôle | Indicateurs | Écran affiché dessous |
|---|---|---|
| ADMIN / COMMERCIAL | À valider par moi, commandes et CA du mois, dettes, alertes stock | `ValidationCommandesForm` |
| RESPONSABLE_STOCK | À préparer, en préparation, prêtes, alertes stock | `PreparationForm` |
| RESPONSABLE_LOGISTIQUE | Prêtes à planifier, prévues aujourd'hui, en cours, échecs | `LivraisonsForm` |
| LIVREUR | À livrer aujourd'hui, en cours, livrées ce mois | `MesLivraisonsForm` |
| COMPTABLE | Commandes à facturer, factures impayées | `ComptabiliteForm` |
| CLIENT | — | `EspaceClientForm` |

---

## 2. La chaîne de travail entre les rôles

Les rôles sont reliés par **la commande** : chacun la fait avancer d'un statut, puis la transmet
au suivant.

```mermaid
flowchart LR
    CL([CLIENT]) -.->|passe commande<br/>contrôleur seulement| CMD[Commande]
    CO([COMMERCIAL]) -->|crée pour un client| CMD
    CMD -->|normale| VAL[VALIDEE]
    CMD -->|exceptionnelle| ATT[EN_ATTENTE_VALIDATION]
    ATT -->|COMMERCIAL valide<br/>ou ADMIN si créée par un commercial| VAL
    VAL -->|RESP. STOCK| PREP[EN_PREPARATION] --> PRETE[PRETE]
    PRETE -->|RESP. LOGISTIQUE planifie| ECL[EN_COURS_LIVRAISON]
    ECL -->|LIVREUR confirme| LIV[LIVREE]
    ECL -->|LIVREUR : échec| PRETE
    VAL -.->|COMPTABLE facture<br/>dès VALIDEE| FAC[Facture → Paiements]
```

L'approvisionnement suit une seconde chaîne :

```mermaid
flowchart LR
    AD([ADMIN]) -->|crée le fournisseur| F[Fournisseur]
    RS([RESP. STOCK]) -->|crée ou modifie le fournisseur| F
    RS -->|réception : n° de bon + lignes| A[AchatFournisseur]
    A -->|entrée de stock automatique| ST[Article.StockActuel]
    CP([COMPTABLE]) -->|paiement ou avance| P[PaiementFournisseur]
    P --> A
    ST -->|permet de valider| CMD[Commandes]
```

| Qui transmet | À qui | Par quoi (statut ou donnée) | Code qui fait le passage |
|---|---|---|---|
| CLIENT ou COMMERCIAL | COMMERCIAL ou ADMIN | commande `EN_ATTENTE_VALIDATION` | `CommandeController.Creer` |
| COMMERCIAL ou ADMIN | RESPONSABLE_STOCK | commande `VALIDEE` (stock déjà retiré) | `CommandeController.Valider` |
| RESPONSABLE_STOCK | RESPONSABLE_LOGISTIQUE | commande `PRETE` | `CommandeController.TerminerPreparation` |
| RESPONSABLE_LOGISTIQUE | LIVREUR | `Livraison` planifiée avec `IdLivreur` | `LivraisonController.Planifier` |
| LIVREUR | RESPONSABLE_LOGISTIQUE | livraison `ECHEC`, commande revenue à `PRETE` | `LivraisonController.SignalerEchec` |
| COMMERCIAL ou ADMIN | COMPTABLE | commande `VALIDEE` ou au-delà, non facturée | `FactureController.GenererDepuisCommande` |
| COMPTABLE | CLIENT | facture visible dans son espace | `FactureController.GetFactures` (filtrée) |
| RESPONSABLE_STOCK | COMPTABLE | achat à payer (`AchatFournisseur`) | `AchatController.EnregistrerReception` |
| ADMIN | tous | comptes et seuils de validation | `UtilisateurController`, `ParametreController` |

Tous les changements de statut passent par
[Controllers/Workflow/WorkflowCommande.cs](Controllers/Workflow/WorkflowCommande.cs), qui vérifie la
transition et enregistre l'historique (qui, quand, motif).

---

## 3. Fiche par rôle

> Comptes de démonstration présents dans la base locale. Mot de passe **Demo@2026** ; admin :
> **admin@erp.local / Admin@2026**.

### 3.1 ADMIN — administrateur

**Mission :** gérer les comptes et les règles de l'entreprise, et superviser l'activité. Il ne
saisit pas les opérations courantes.

**Ce qu'il fait**
- Il crée les comptes internes, change leur rôle, les active ou les désactive, et réinitialise
  les mots de passe.
- Il règle les seuils de validation : montant (5 000 DT) et remise (10 %).
- Il valide ou refuse les commandes **créées par un commercial**. Un commercial ne peut pas valider
  sa propre commande.
- Il est le seul à modifier les **prix de vente**.
- Il crée et modifie les fournisseurs.
- Il consulte les clients, produits, stock, réceptions, soldes fournisseurs, livraisons, factures
  et statistiques.

**Fichiers**

| Couche | Fichier | Utilisation par l'ADMIN |
|---|---|---|
| Écran | `Forms/Admin/UtilisateursForm.cs` | Comptes (`CompteInterneDialog`) |
| Écran | `Forms/Admin/ParametresForm.cs` | Seuils |
| Écran | `Forms/Commandes/ValidationCommandesForm.cs` | Commandes à valider |
| Écran | `GestionArticleForm.cs` | Prix de vente (champ déverrouillé) |
| Écran | `Forms/Achats/FournisseursForm.cs` | Fournisseurs et soldes |
| Écran | `Forms/Analytics/TableauDeBordForm.cs` | Statistiques |
| Contrôleur | `UtilisateurController`, `ParametreController` | `CreerCompteInterne`, `ModifierRole`, `DefinirActif`, `Modifier` |
| Contrôleur | `CommandeController` | `Valider`, `Refuser` |
| Contrôleur | `ArticleController` | `Modifier` (prix) |
| Contrôleur | `StatistiquesController` | `GetIndicateurs`, `GetTopClients`… |
| Tables | `Utilisateur`, `Role`, `ParametreValidation`, `Commande`, `Article` | |

**Règle propre à l'ADMIN**

```csharp
// Controllers/CommandeController.cs — VerifierDroitDecision
if (role == CodesRole.Admin)
{
    // L'admin ne décide que sur les commandes créées par un commercial
    // (ou s'il n'existe aucun commercial actif).
    if (roleCreateur != CodesRole.Commercial && !aucunCommercial)
        throw new AccesRefuseException("Cette commande doit être traitée par un commercial...");
}
```

```csharp
// Controllers/UtilisateurController.cs — DefinirActif
// On ne peut pas se désactiver soi-même, ni désactiver le dernier administrateur.
```

**Relations :** il crée les comptes de tous les autres rôles. Il valide les commandes du COMMERCIAL.
Ses seuils décident si une commande part en validation.

---

### 3.2 COMMERCIAL

**Mission :** vendre. Il gère les clients, saisit les commandes et décide sur les commandes des
autres.

**Démo :** `commercial@erp.local` (Karim Haddad).

**Ce qu'il fait**
- Il ajoute, modifie, supprime et recherche des clients, et peut relier une fiche client à un compte.
- Il crée une commande : client, produits, quantités, remise. Le **contrôle automatique** décide
  ensuite :
  - commande normale : `VALIDEE`, stock retiré ;
  - montant > seuil, remise > seuil ou stock insuffisant : `EN_ATTENTE_VALIDATION`.
- Il modifie une commande en attente ou validée tant qu'elle n'est pas facturée.
- Il valide ou refuse, avec un motif, les commandes créées **par un autre** (par exemple par un client).
- Il annule une commande non facturée (le stock est réintégré).
- Il consulte les produits, le stock, les livraisons et les statistiques.

**Fichiers**

| Couche | Fichier | Utilisation par le COMMERCIAL |
|---|---|---|
| Écran | `GestionClientForm.cs` | Fiches clients |
| Écran | `CommandeForm.cs` + `Views/SelectionClientForm`, `Views/SelectionArticleForm` | Nouvelle commande |
| Écran | `Forms/Commandes/ListeCommandesForm.cs`, `ModifierCommandeForm.cs`, `AjoutLigneCommandeForm.cs`, `CommandeDetailForm.cs` | Suivi et modification |
| Écran | `Forms/Commandes/ValidationCommandesForm.cs` | Décision |
| Contrôleur | `ClientController` | `Ajouter`, `Modifier`, `Supprimer`, `LierCompte` |
| Contrôleur | `CommandeController` | `Creer`, `ModifierCommande`, `Valider`, `Refuser`, `Annuler` |
| Brique | `WorkflowCommande`, `StockOperations`, `ParametreController.Lire` | Statuts, stock, seuils |
| Tables | `Client`, `Commande`, `LigneCommande`, `HistoriqueStatutCommande`, `MouvementStock` | |

**Règle propre au COMMERCIAL**

```csharp
// Controllers/CommandeController.cs — VerifierDroitDecision
if (role == CodesRole.Commercial && commande.CreeParUtilisateurId == Session.Utilisateur.IdUtilisateur)
    throw new AccesRefuseException(
        "Vous ne pouvez pas valider ou refuser une commande que vous avez créée : " +
        "elle doit être traitée par l'administrateur.");
```

**Relations :**
- il reçoit les commandes des CLIENTS et les décide ;
- ses propres commandes exceptionnelles vont à l'ADMIN ;
- ses commandes validées passent au RESPONSABLE_STOCK, puis au COMPTABLE pour la facture.

---

### 3.3 RESPONSABLE_STOCK

**Mission :** tenir le catalogue et le stock, recevoir la marchandise et préparer les commandes.

**Démo :** `stock@erp.local` (Mouna Jebali).

**Ce qu'il fait**
- Il ajoute et modifie les produits (catégorie, fournisseur, TVA, seuil minimum), **sauf le prix**.
- Il enregistre les entrées, sorties et inventaires manuels (motif obligatoire) et surveille les
  alertes « sous le seuil ».
- Il crée et modifie les fournisseurs.
- Il saisit les **réceptions** : fournisseur, n° de bon et lignes. Le stock augmente dans la même
  transaction.
- Il prépare les commandes : `VALIDEE` → « Démarrer » → `EN_PREPARATION` → « Terminer » → `PRETE`.

**Fichiers**

| Couche | Fichier | Utilisation par le RESPONSABLE_STOCK |
|---|---|---|
| Écran | `GestionArticleForm.cs` | Produits (prix verrouillé) |
| Écran | `Forms/Stock/GestionStockForm.cs`, `HistoriqueStockForm.cs` | Stock et mouvements |
| Écran | `Forms/Stock/PreparationForm.cs` | Préparation |
| Écran | `Forms/Achats/FournisseursForm.cs`, `AchatsForm.cs` (`ReceptionForm`) | Fournisseurs et réceptions |
| Contrôleur | `ArticleController`, `CategorieController` | `Ajouter`, `Modifier`, `Supprimer` |
| Contrôleur | `StockController` | `EnregistrerEntree`, `EnregistrerSortie`, `Ajuster`, `GetArticlesSousSeuil` |
| Contrôleur | `FournisseurController`, `AchatController` | `Ajouter`, `EnregistrerReception`, `AnnulerAchat` |
| Contrôleur | `CommandeController` | `DemarrerPreparation`, `TerminerPreparation` |
| Tables | `Article`, `Categorie`, `MouvementStock`, `Fournisseur`, `AchatFournisseur`, `DetailAchat` | |

**Règle :** le prix est réservé à l'ADMIN (`Permission.ProduitsModifierPrix`, que le
RESPONSABLE_STOCK n'a pas). Le stock est modifié **uniquement** par `StockOperations.AppliquerVariation`,
qui fait un UPDATE atomique « seulement si le stock reste ≥ 0 ».

**Relations :**
- il reçoit les commandes `VALIDEE` du COMMERCIAL ou de l'ADMIN ;
- il transmet les commandes `PRETE` au RESPONSABLE_LOGISTIQUE ;
- ses réceptions créent les dettes que le COMPTABLE paie.

---

### 3.4 RESPONSABLE_LOGISTIQUE

**Mission :** organiser les livraisons.

**Démo :** `logistique@erp.local` (Walid Gharbi).

**Ce qu'il fait**
- Il voit les commandes `PRETE` et les **planifie** : livreur, date, adresse. La commande passe en
  `EN_COURS_LIVRAISON`.
- Il réaffecte une livraison planifiée à un autre livreur ou à une autre date.
- Il traite les échecs :
  - replanification ;
  - ou **retour définitif** : stock réintégré, commande annulée, refusé si la commande est facturée.
- Il consulte l'historique des livraisons et les commandes.

**Fichiers**

| Couche | Fichier | Utilisation par le RESPONSABLE_LOGISTIQUE |
|---|---|---|
| Écran | `Forms/Logistique/LivraisonsForm.cs` (`PlanificationDialog`) | Planification et suivi ; bouton « Bon de livraison » (ouvrir, ou émettre s'il manque) |
| Contrôleur | `LivraisonController` | `GetCommandesPretes`, `GetLivreurs`, `Planifier`, `Reaffecter`, `EnregistrerRetour` |
| Brique | `WorkflowCommande`, `StockOperations` | Statut de la commande, réintégration |
| Tables | `Livraison`, `HistoriqueLivraison`, `Commande` | |

**Règle :** seul un livreur **actif** peut être affecté.

```csharp
// Controllers/LivraisonController.cs
private static void VerifierLivreur(GestionCommandeEntities ctx, int idLivreur)
{
    if (!ctx.Utilisateurs.Any(u => u.IdUtilisateur == idLivreur && u.CodeRole == CodesRole.Livreur && u.Actif))
        throw new BusinessException("Sélectionnez un livreur actif.");
}
```

**Relations :** il reçoit les commandes `PRETE` du RESPONSABLE_STOCK, confie la livraison au
LIVREUR et récupère ses échecs.

---

### 3.5 LIVREUR

**Mission :** livrer. Il ne voit **que ses livraisons**.

**Démo :** `livreur@erp.local` (Hatem Mansour).

**Ce qu'il fait**
- Il voit les livraisons qui lui sont affectées et les produits à livrer.
- Il démarre une livraison (`PLANIFIEE` → `EN_COURS`).
- Il confirme la livraison : livraison `LIVREE` et commande `LIVREE`.
- Il signale un échec avec un commentaire obligatoire. La commande revient à `PRETE`.

**Fichiers**

| Couche | Fichier | Utilisation par le LIVREUR |
|---|---|---|
| Écran | `Forms/Logistique/MesLivraisonsForm.cs` | Sa tournée |
| Contrôleur | `LivraisonController` | `GetLivraisons` (filtrée), `GetArticlesALivrer`, `Demarrer`, `Confirmer`, `SignalerEchec` |
| Tables | `Livraison` (`IdLivreur` = son `IdUtilisateur`), `HistoriqueLivraison` | |

**Règles propres au LIVREUR** (une seule permission : `LivraisonsEffectuer`)

```csharp
// Controllers/LivraisonController.cs — GetLivraisons : il ne voit que les siennes
if (!Autorisation.Peut(Permission.LivraisonsConsulter))
{
    int moi = Session.Utilisateur.IdUtilisateur;
    requete = requete.Where(l => l.IdLivreur == moi);
}

// Démarrer / Confirmer / SignalerEchec : il n'agit que sur ses livraisons
if (livraison.IdLivreur != Session.Utilisateur.IdUtilisateur)
    throw new AccesRefuseException("Cette livraison ne vous est pas affectée.");
```

**Relations :** il reçoit ses livraisons du RESPONSABLE_LOGISTIQUE et lui renvoie les échecs. Sa
confirmation clôt la commande, que le CLIENT voit comme livrée.

---

### 3.6 COMPTABLE

**Mission :** gérer l'argent. Il facture et encaisse auprès des clients, et paie les fournisseurs.

**Démo :** `comptable@erp.local` (Ines Sassi).

**Ce qu'il fait**
- Il **facture** une commande dès qu'elle est `VALIDEE`. La facture garde une copie figée du client
  et des produits, applique la remise, puis ajoute la TVA et le timbre fiscal.
- Il enregistre les **paiements clients** (montant ≤ reste à payer, mode, référence). Le statut passe
  de `NON_PAYEE` à `PARTIELLEMENT_PAYEE`, puis `PAYEE`. Il peut annuler un paiement avec un motif.
- Il enregistre les **paiements fournisseurs** : règlement d'un achat ou avance. Il peut aussi les
  annuler avec un motif.
- Il consulte les soldes fournisseurs (achats − paiements, toujours calculés), les clients et les
  commandes.
- Il imprime les factures et les exporte en PDF.

**Fichiers**

| Couche | Fichier | Utilisation par le COMPTABLE |
|---|---|---|
| Écran | `Forms/Facturation/ComptabiliteForm.cs` (`PaiementClientDialog`, `PaiementsFactureForm`) | À facturer, impayés |
| Écran | `Forms/Facturation/ListeFacturesForm.cs`, `FactureImpression.cs` | Factures et impression |
| Écran | `Forms/Achats/FournisseursForm.cs` (`FicheFournisseurForm`) | Paiements fournisseurs et soldes |
| Contrôleur | `FactureController` | `GenererDepuisCommande`, `EnregistrerPaiement`, `AnnulerPaiement`, `GetFactures` |
| Contrôleur | `AchatController` | `EnregistrerPaiement`, `AnnulerPaiement`, `GetSoldesFournisseurs`, `GetTotalDettes` |
| Brique | `ParametresApplication` | En-tête société et timbre fiscal |
| Tables | `Facture`, `LigneFacture`, `Paiement`, `PaiementFournisseur`, `AchatFournisseur` | |

**Règle :** une commande facturée n'est plus modifiable, annulable ni retournable
(`CommandeController.EstFacturee`). Les montants ne sont jamais modifiés : on annule avec un motif.

**Relations :**
- il facture les commandes validées par le COMMERCIAL ou l'ADMIN ;
- ses factures sont visibles par le CLIENT ;
- il paie les achats saisis par le RESPONSABLE_STOCK.

---

### 3.7 CLIENT (rôle externe)

**Mission :** passer commande et suivre ses commandes, livraisons et factures.

**Démo :** `client@erp.local` (Youssef Kammoun, fiche client n° 6).

**Ce qu'il fait**
- Il **s'inscrit seul** depuis l'écran de connexion. Le rôle CLIENT est imposé et une fiche `Client`
  est créée et reliée au compte.
- Passer commande est **prévu dans le contrôleur** (`VerifierDroitCreation` : pour lui-même
  seulement, sans remise, origine `CLIENT`). Mais **aucun écran ne le propose encore** :
  `EspaceClientForm` n'a pas de bouton « Nouvelle commande ». La commande de démo n° 8 a été
  créée par programme.
- Il consulte **uniquement** ses commandes (détail, historique), le suivi de ses livraisons et ses
  factures, qu'il peut imprimer.
- Il peut annuler sa commande tant qu'elle est en attente ou validée et non facturée.

**Fichiers**

| Couche | Fichier | Utilisation par le CLIENT |
|---|---|---|
| Écran | `Forms/Auth/AccueilForm.cs` | Inscription |
| Écran | `Forms/Client/EspaceClientForm.cs` | Son portail (ouvert par `TableauRoleForm`) |
| Écran | `Forms/Commandes/CommandeDetailForm.cs`, `Facturation/FactureImpression.cs` | Détail, impression |
| Contrôleur | `AuthController` | `Inscrire` |
| Contrôleur | `CommandeController`, `LivraisonController`, `FactureController` | Lectures **filtrées** sur son `CodeClient` |
| Tables | `Utilisateur` ↔ `Client` (`Client.UtilisateurId`), `Commande`, `Livraison`, `Facture` | |

**Lien entre le compte et la fiche client.** Le compte `Utilisateur` est relié à une fiche `Client`
par `Client.UtilisateurId`. À la connexion, `Session.Utilisateur.CodeClient` est rempli, et tous les
filtres se basent dessus.

**Règles propres au CLIENT** (une seule permission : `EspaceClient`)

```csharp
// Controllers/CommandeController.cs — VerifierDroitCreation
if (Session.Utilisateur.CodeRole == CodesRole.Client)
{
    Autorisation.Exiger(Permission.EspaceClient);
    if (Session.Utilisateur.CodeClient != codeClient)
        throw new AccesRefuseException("Vous ne pouvez commander que pour votre propre compte.");
    if (remise != 0)
        throw new AccesRefuseException("Un client ne peut pas appliquer de remise.");
    return OrigineCommande.Client;
}

// Controllers/CommandeController.cs — GetCommandes : le filtre est forcé
Autorisation.ExigerUneDe(Permission.CommandesConsulter, Permission.EspaceClient);
if (Session.Utilisateur.CodeRole == CodesRole.Client)
    codeClient = Session.Utilisateur.CodeClient ?? -1;   // impossible de voir un autre client

// Controllers/CommandeController.cs — VerifierProprietaireClient
if (Session.Utilisateur.CodeRole == CodesRole.Client &&
    commande.CodeClient != Session.Utilisateur.CodeClient)
    throw new AccesRefuseException("Cette commande ne vous appartient pas.");

// Controllers/FactureController.cs — VerifierProprietaire
if (Session.Utilisateur.CodeRole == CodesRole.Client && Session.Utilisateur.CodeClient != codeClient)
    throw new AccesRefuseException("Cette facture ne vous appartient pas.");
```

**Relations :**
- ses commandes sont décidées par le COMMERCIAL ;
- elles sont préparées par le RESPONSABLE_STOCK et livrées par le LIVREUR ;
- elles sont facturées par le COMPTABLE.

---

## 4. Tableau récapitulatif des permissions

Ce tableau reprend exactement `Autorisation.Matrice`.

| Permission | ADMIN | COMMERCIAL | RESP. STOCK | RESP. LOGIST. | LIVREUR | COMPTABLE | CLIENT |
|---|:-:|:-:|:-:|:-:|:-:|:-:|:-:|
| ClientsConsulter | ✔ | ✔ | | | | ✔ | |
| ClientsGerer | | ✔ | | | | | |
| CommandesConsulter | ✔ | ✔ | ✔ | ✔ | | ✔ | |
| CommandesCreer | | ✔ | | | | | |
| CommandesModifier | | ✔ | | | | | |
| CommandesValider | ✔ | ✔ | | | | | |
| CommandesAnnuler | | ✔ | | | | | |
| CommandesPreparer | | | ✔ | | | | |
| ProduitsConsulter | ✔ | ✔ | ✔ | | | | |
| ProduitsGerer | | | ✔ | | | | |
| ProduitsModifierPrix | ✔ | | | | | | |
| StockConsulter | ✔ | ✔ | ✔ | | | | |
| StockGerer | | | ✔ | | | | |
| FournisseursConsulter | ✔ | | ✔ | | | ✔ | |
| FournisseursGerer | ✔ | | ✔ | | | | |
| AchatsConsulter | ✔ | | ✔ | | | ✔ | |
| AchatsGerer | | | ✔ | | | | |
| PaiementsFournisseurGerer | | | | | | ✔ | |
| FinanceFournisseurConsulter | ✔ | | | | | ✔ | |
| FacturesConsulter | ✔ | | | | | ✔ | |
| FacturesGerer | | | | | | ✔ | |
| PaiementsClientsGerer | | | | | | ✔ | |
| LivraisonsConsulter | ✔ | ✔ | | ✔ | | | |
| LivraisonsPlanifier | | | | ✔ | | | |
| LivraisonsEffectuer | | | | | ✔ | | |
| BonsLivraisonConsulter | ✔ | ✔ | ✔ | ✔ | | ✔ | |
| StatistiquesConsulter | ✔ | ✔ | | | | | |
| TableauFinancierConsulter | ✔ | | | | | ✔ | |
| UtilisateursGerer | ✔ | | | | | | |
| ParametresGerer | ✔ | | | | | | |
| EspaceClient | | | | | | | ✔ |

> Le CLIENT annule ses commandes depuis son espace **sans** la permission `CommandesAnnuler`. Le
> contrôleur l'autorise avec `EspaceClient`, puis vérifie qu'il est bien le propriétaire
> (`ExigerUneDe(CommandesAnnuler, EspaceClient)`). La création suit la même règle dans
> `VerifierDroitCreation`, mais aucun écran ne la propose encore.

## 5. Ajouter ou modifier un droit

1. Ajouter la valeur dans `enum Permission` ([Autorisation.cs](Controllers/Securite/Autorisation.cs)).
2. L'ajouter aux rôles concernés dans `Matrice`.
3. Appeler `Autorisation.Exiger(Permission.X)` au début de la méthode du contrôleur.
4. Si un écran est concerné, créer son entrée dans `ShellForm.EntreesMenu()` avec la même permission.
5. Mettre à jour le tableau de la section 4.
