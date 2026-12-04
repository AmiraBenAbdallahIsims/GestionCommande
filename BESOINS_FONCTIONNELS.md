# SmartCommande ERP — Besoins fonctionnels par rôle

Ce document décrit **ce que chaque utilisateur doit pouvoir faire** dans l'application, rôle par
rôle. Chaque besoin porte un identifiant (`BF-…`) pour pouvoir y faire référence.

- Présentation générale et architecture du projet : [PRESENTATION_PROJET.md](PRESENTATION_PROJET.md)
- Détail technique des rôles (droits dans le code) : [ROLES.md](ROLES.md)

---

## 1. Les acteurs

L'application distingue **7 rôles**. Chaque compte a un seul rôle, qui détermine le menu affiché et
les opérations autorisées.

| Rôle | Type | Mission |
|---|---|---|
| **Administrateur** | Interne | Gérer les comptes et les règles de l'entreprise, superviser l'activité |
| **Commercial** | Interne | Gérer les clients, saisir et valider les commandes |
| **Responsable stock** | Interne | Tenir le catalogue et le stock, recevoir la marchandise, préparer les commandes |
| **Responsable logistique** | Interne | Planifier les livraisons et les affecter aux livreurs |
| **Livreur** | Interne | Effectuer ses livraisons et confirmer la réception |
| **Comptable** | Interne | Facturer, encaisser les clients, payer les fournisseurs |
| **Client** | Externe | Passer commande et suivre ses commandes, livraisons et factures |

```mermaid
flowchart LR
    CL([Client]) -->|passe commande| C[Commande]
    CO([Commercial]) -->|crée / valide| C
    AD([Administrateur]) -->|valide les cas<br/>exceptionnels| C
    C -->|validée| RS([Responsable stock])
    RS -->|prête| RL([Responsable logistique])
    RL -->|affecte| LV([Livreur])
    LV -->|livrée| CL
    C -->|validée| CP([Comptable])
    CP -->|facture| CL
```

---

## 2. Besoins communs à tous les utilisateurs

| Id | Besoin |
|---|---|
| BF-COM-01 | Se connecter avec une adresse e-mail et un mot de passe. |
| BF-COM-02 | Changer son mot de passe. Le changement est **obligatoire** à la première connexion après un mot de passe provisoire. |
| BF-COM-03 | Voir un **accueil propre à son rôle** : indicateurs clés et liste des tâches à traiter. |
| BF-COM-04 | Consulter son profil : nom, prénom, e-mail, rôle. |
| BF-COM-05 | Ne voir dans le menu **que les écrans autorisés** pour son rôle. |
| BF-COM-06 | Se déconnecter et revenir à l'écran de connexion. |
| BF-COM-07 | Recevoir un message clair quand une opération est refusée (droit absent, règle de gestion, saisie invalide). |

---

## 3. Administrateur

**Mission :** gérer les comptes et les règles de l'entreprise. Il ne saisit pas les opérations
courantes.

### Gestion des comptes
| Id | Besoin |
|---|---|
| BF-ADM-01 | Consulter la liste des comptes utilisateurs. |
| BF-ADM-02 | Créer un compte interne (commercial, stock, logistique, livreur, comptable, administrateur) avec un mot de passe provisoire généré. |
| BF-ADM-03 | Changer le rôle d'un compte. |
| BF-ADM-04 | Activer ou désactiver un compte. Il ne peut ni se désactiver lui-même, ni désactiver le dernier administrateur. |
| BF-ADM-05 | Réinitialiser le mot de passe d'un utilisateur. |

### Règles de gestion
| Id | Besoin |
|---|---|
| BF-ADM-06 | Définir le **seuil de montant** (5 000 DT par défaut) au-delà duquel une commande doit être validée manuellement. |
| BF-ADM-07 | Définir le **seuil de remise** (10 % par défaut) au-delà duquel une commande doit être validée manuellement. |
| BF-ADM-08 | Être le **seul** à pouvoir modifier les prix de vente des produits. |

### Supervision
| Id | Besoin |
|---|---|
| BF-ADM-09 | Valider ou refuser (avec motif) les commandes exceptionnelles **créées par un commercial**, puisqu'un commercial ne peut pas valider sa propre commande. |
| BF-ADM-10 | Créer et modifier les fournisseurs. |
| BF-ADM-11 | Consulter les clients, produits, stock, réceptions, soldes fournisseurs, livraisons, bons de livraison et factures. |
| BF-ADM-12 | Consulter le **tableau de bord** : chiffre d'affaires, commandes par période et par statut, meilleurs produits et clients. |

---

## 4. Commercial

**Mission :** vendre. Il gère les clients et les commandes.

### Clients
| Id | Besoin |
|---|---|
| BF-COMM-01 | Rechercher, ajouter, modifier et supprimer une fiche client. La suppression est refusée si le client a des commandes. |
| BF-COMM-02 | Relier une fiche client à un compte client existant. |
| BF-COMM-03 | Consulter les commandes d'un client. |

### Commandes
| Id | Besoin |
|---|---|
| BF-COMM-04 | Créer une commande : client, adresse de livraison, produits, quantités et remise éventuelle. |
| BF-COMM-05 | Voir, pour chaque produit choisi, s'il est **disponible** ou en **stock épuisé**, et être alerté si la quantité demandée dépasse le stock. |
| BF-COMM-06 | Obtenir un **contrôle automatique** à l'enregistrement : la commande est validée directement, ou mise en attente si le montant dépasse le seuil, si la remise dépasse le seuil ou si le stock est insuffisant. Les motifs sont affichés. |
| BF-COMM-07 | Modifier une commande en attente ou validée, tant qu'elle n'est ni en préparation ni facturée. |
| BF-COMM-08 | Valider ou refuser (motif obligatoire) les commandes en attente **créées par d'autres** (notamment les commandes des clients). |
| BF-COMM-09 | Annuler une commande non facturée. Si elle était validée, le stock est réintégré. |
| BF-COMM-10 | Traiter les **demandes d'annulation** des clients : accepter, ou refuser avec un motif. |
| BF-COMM-11 | Consulter la liste des commandes (filtres par date et statut), le détail et l'historique des statuts. |

### Consultation
| Id | Besoin |
|---|---|
| BF-COMM-12 | Consulter les produits, le stock, les livraisons et les bons de livraison. |
| BF-COMM-13 | Consulter le tableau de bord des ventes. |

---

## 5. Responsable stock

**Mission :** tenir le catalogue et le stock, approvisionner et préparer les commandes.

### Catalogue
| Id | Besoin |
|---|---|
| BF-STK-01 | Ajouter, modifier et supprimer un produit : désignation, catégorie, fournisseur principal, TVA, seuil minimum. Le prix reste réservé à l'administrateur. |
| BF-STK-02 | Être alerté des produits dont le stock est **sous le seuil minimum**. |

### Stock
| Id | Besoin |
|---|---|
| BF-STK-03 | Enregistrer une entrée, une sortie ou un inventaire manuel, avec un motif obligatoire. |
| BF-STK-04 | Consulter l'**historique des mouvements** de stock (filtres : produit, période, type) : quantité, stock après mouvement, commande liée, auteur. |
| BF-STK-05 | Avoir la garantie que le stock ne devient **jamais négatif**, même si plusieurs utilisateurs travaillent en même temps. |

### Fournisseurs et réceptions
| Id | Besoin |
|---|---|
| BF-STK-06 | Créer, modifier et désactiver un fournisseur. |
| BF-STK-07 | Enregistrer une **réception de marchandise** : fournisseur, n° de bon, lignes (produit, quantité, prix d'achat). Le stock augmente automatiquement. |
| BF-STK-08 | Annuler une réception avec un motif. C'est refusé si elle a déjà été payée ou si le stock reçu a été consommé. |

### Préparation des commandes
| Id | Besoin |
|---|---|
| BF-STK-09 | Voir les commandes validées à préparer. |
| BF-STK-10 | Démarrer la préparation d'une commande, puis la marquer **prête**. Elle est alors transmise à la logistique. |
| BF-STK-11 | Confirmer la **remise en rayon** d'une commande dont l'annulation a été acceptée. Le stock est réintégré et la commande annulée. |

---

## 6. Responsable logistique

**Mission :** organiser les livraisons.

| Id | Besoin |
|---|---|
| BF-LOG-01 | Voir les commandes **prêtes** à livrer. |
| BF-LOG-02 | **Planifier une livraison** : choisir un livreur actif, une date et l'adresse. La commande passe « en cours de livraison ». |
| BF-LOG-03 | Obtenir automatiquement le **bon de livraison** à la planification : numéro unique, client, adresse, articles et quantités. |
| BF-LOG-04 | Réaffecter une livraison planifiée à un autre livreur ou à une autre date. |
| BF-LOG-05 | Traiter un échec de livraison : replanifier, ou enregistrer un **retour définitif** (stock réintégré, commande annulée). Le retour est refusé si la commande est facturée. |
| BF-LOG-06 | Consulter le suivi et l'historique des livraisons. |
| BF-LOG-07 | Rechercher et consulter les bons de livraison (numéro, commande, client, livreur, statut, période), puis les imprimer ou les exporter en PDF. |

---

## 7. Livreur

**Mission :** livrer. Il ne voit **que les livraisons qui lui sont affectées**.

| Id | Besoin |
|---|---|
| BF-LIV-01 | Voir ses livraisons et la liste des produits à livrer. |
| BF-LIV-02 | Consulter et imprimer le bon de livraison avant le départ. |
| BF-LIV-03 | Démarrer une livraison. |
| BF-LIV-04 | Confirmer la livraison en saisissant le **nom du réceptionnaire** qui a signé le bon. La livraison et la commande passent à « livrée ». |
| BF-LIV-05 | Signaler un **échec** avec un commentaire obligatoire. La commande redevient prête et le bon est clos (« non livré »). |
| BF-LIV-06 | Ne pas pouvoir agir sur une livraison affectée à un autre livreur. |

---

## 8. Comptable

**Mission :** gérer l'argent de l'entreprise.

### Facturation et clients
| Id | Besoin |
|---|---|
| BF-CPT-01 | Voir les commandes **à facturer** (validées et non facturées). |
| BF-CPT-02 | Générer la facture d'une commande. La facture garde une copie figée du client et des produits, applique la remise, calcule la TVA et ajoute le timbre fiscal. |
| BF-CPT-03 | Enregistrer un **paiement client** (montant au plus égal au reste à payer, mode, référence). Le statut passe de « non payée » à « partiellement payée », puis « payée ». |
| BF-CPT-04 | Annuler un paiement avec un motif. Les montants ne sont jamais modifiés. |
| BF-CPT-05 | Consulter la liste des factures (filtres par date et statut de paiement), les imprimer et les exporter en PDF. |

### Fournisseurs
| Id | Besoin |
|---|---|
| BF-CPT-06 | Enregistrer un **paiement fournisseur** : règlement d'une réception ou avance. |
| BF-CPT-07 | Annuler un paiement fournisseur avec un motif. |
| BF-CPT-08 | Consulter le **solde de chaque fournisseur** (achats − paiements, toujours recalculé) et le total des dettes. |

### Consultation
| Id | Besoin |
|---|---|
| BF-CPT-09 | Consulter les clients, les commandes, les réceptions et les bons de livraison (justificatifs). |

---

## 9. Client

**Mission :** commander et suivre ses commandes. Il ne voit **que ses propres données**.

### Compte
| Id | Besoin |
|---|---|
| BF-CLI-01 | **S'inscrire seul** depuis l'écran de connexion. Une fiche client est créée et reliée au compte. |

### Commandes
| Id | Besoin |
|---|---|
| BF-CLI-02 | Passer une commande pour lui-même, sans remise. L'adresse de sa fiche est proposée par défaut. |
| BF-CLI-03 | Voir devant chaque produit choisi s'il est **« Disponible »** ou en **« Stock épuisé »** (en rouge). Un produit épuisé ne peut pas être ajouté. |
| BF-CLI-04 | Être **alerté si la quantité demandée dépasse le stock disponible**, et devoir ajuster la quantité avant d'ajouter le produit. |
| BF-CLI-05 | Savoir que sa commande est **examinée par un commercial** avant d'être confirmée : une commande client n'est jamais validée automatiquement. |
| BF-CLI-06 | Modifier sa commande tant qu'elle n'est pas en préparation. Une commande déjà validée repasse alors en attente de validation. |
| BF-CLI-07 | Annuler directement sa commande si elle est en attente ou validée, et non facturée. |
| BF-CLI-08 | **Demander l'annulation** (motif obligatoire) d'une commande en préparation ou prête. La demande est traitée par un commercial. |
| BF-CLI-09 | Consulter le détail et l'historique de ses commandes, ainsi que l'état de livraison et d'annulation. |

### Livraison et factures
| Id | Besoin |
|---|---|
| BF-CLI-10 | Consulter le bon de livraison de ses commandes et **confirmer lui-même la réception** (confirmation électronique). |
| BF-CLI-11 | Consulter ses factures, les afficher et les télécharger en PDF. |

**Règles d'annulation pour le client**

| Statut de la commande | Ce que peut faire le client |
|---|---|
| En attente de validation, validée | Annulation directe (stock réintégré si la commande était validée) |
| En préparation, prête | Demande d'annulation, acceptée ou refusée par un commercial |
| En cours de livraison | Impossible : refuser le colis auprès du livreur |
| Livrée, ou facturée | Impossible : retour de marchandise auprès du service commercial |

---

## 10. Besoins non fonctionnels

| Id | Besoin |
|---|---|
| BNF-01 | **Sécurité des droits :** chaque opération vérifie le rôle côté métier, pas seulement en masquant les boutons. |
| BNF-02 | **Mots de passe** jamais stockés en clair (hachage PBKDF2-SHA256 salé), avec au moins 8 caractères, une lettre et un chiffre. |
| BNF-03 | **Traçabilité :** chaque changement de statut d'une commande ou d'une livraison et chaque mouvement de stock enregistre qui, quand et pourquoi. |
| BNF-04 | **Intégrité :** les opérations liées (commande + stock, réception + stock, planification + bon de livraison) sont enregistrées dans une même transaction. |
| BNF-05 | **Documents figés :** une facture ou un bon de livraison ne change plus si la fiche client ou produit est modifiée ensuite. |
| BNF-06 | **Ergonomie :** interface homogène (thème commun, statuts en couleur, messages en français) qui reste lisible sur différentes tailles d'écran. |
