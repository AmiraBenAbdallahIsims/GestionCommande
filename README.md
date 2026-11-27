# GestionCommande

Application de gestion commerciale (Windows Forms, .NET Framework 4.7.2, SQL Server)
: clients, articles, commandes, **stocks**, **facturation** et **tableau de bord**.

## Architecture

```
GestionCommande (WinForms) ─┬─> Controllers (règles métier) ──> DataAccess (EF6 Database First) ──> Models
Views (WinForms) ───────────┘            │                                                         ▲
TestConnexion ──> DataAccess             └─────────────────────────────────────────────────────────┘
```

| Projet | Rôle |
|---|---|
| `Models` | Entités POCO **générées par EF6** (`GestionCommandeModel.tt`), compléments dans `Partials/`, objets de lecture dans `Dto/`. Aucune dépendance à Entity Framework. |
| `DataAccess` | Modèle `GestionCommandeModel.edmx`, `GestionCommandeEntities` (DbContext), `ContexteFactory`. |
| `Controllers` | Logique métier : Client, Article, Categorie, Commande, Stock, Facture, Statistiques. |
| `GestionCommande` | Interface : formulaires existants + `Forms/` (Stock, Commandes, Facturation, Analytics). |
| `Views` | Formulaires de sélection client / article. |
| `TestConnexion` | Test de connexion et de validation du modèle EF. |

## Base de données

- Script d'évolution (idempotent, uniquement des ajouts) : `Database/01_Evolution_Stock_Facturation.sql`.
- Chaîne de connexion : `GestionCommande/App.config` (`GestionCommandeEntities`, modifier `data source`).

## Règles de gestion

- **Enregistrer une commande = la valider** : le stock est vérifié puis décrémenté dans la même
  transaction ; refus si un article manque de stock. Le prix unitaire est figé sur la ligne.
- Statuts : `Validee` → `Facturee` (facture générée) ou `Annulee` (stock réintégré).
- Stock : modifié uniquement par des mouvements (entrée, sortie, inventaire), tous historisés.
- Facture : une par commande ; client et désignations copiés ; TVA par article (19 % par défaut) ;
  montants au millime ; TTC = HT + TVA + timbre fiscal (`Facture.TimbreFiscal` dans App.config).
- Impression : aperçu, impression et export PDF (imprimante « Microsoft Print to PDF »).
  Coordonnées de la société : clés `Societe.*` dans App.config.

## Mettre à jour le modèle EF après une modification de la base

Dans Visual Studio : ouvrir `DataAccess/GestionCommandeModel.edmx` > clic droit >
*Mettre à jour le modèle à partir de la base de données*, puis clic droit sur
`DataAccess/GestionCommandeModel.Context.tt` et `Models/GestionCommandeModel.tt` >
*Exécuter l'outil personnalisé*. Ne pas modifier les fichiers générés : utiliser `Models/Partials`.
