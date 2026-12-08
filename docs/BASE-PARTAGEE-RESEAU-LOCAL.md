# Base de données partagée (MySQL avec XAMPP) sur le réseau local

Tous les postes de l'équipe utilisent **la même base MySQL**, hébergée avec **XAMPP sur un seul PC du réseau local**
(le « PC serveur »). Pas de service en ligne, pas de SQLite : tout reste dans la salle, sur le même Wi‑Fi ou le même switch.

```
PC serveur (XAMPP : MySQL)  <----- réseau local ----->  PC 1, PC 2, PC 3... (Pressing Manager)
        192.168.1.10                                       chacun pointe vers 192.168.1.10
```

## 1. Sur le PC serveur (une seule fois)

1. **Installer XAMPP** (apachefriends.org). Ouvrir le **XAMPP Control Panel** et cliquer sur **Start** à côté de **MySQL**
   (et de **Apache** si on veut utiliser phpMyAdmin). Pour que MySQL démarre avec Windows, cocher la case de service à gauche de MySQL.
2. **Créer la base et le compte.** Ouvrir http://localhost/phpmyadmin, onglet **SQL**, coller puis exécuter :
   ```sql
   CREATE DATABASE IF NOT EXISTS pressingmanager CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
   CREATE USER IF NOT EXISTS 'pressing'@'%' IDENTIFIED BY 'UnMotDePasseSolide';
   GRANT ALL PRIVILEGES ON pressingmanager.* TO 'pressing'@'%';
   FLUSH PRIVILEGES;
   ```
   `'%'` signifie « depuis n'importe quel PC du réseau ». Le compte `root` de XAMPP reste limité à ce PC : ne pas l'utiliser depuis les autres postes.
   Il est important de créer la base en **utf8mb4** (accents).
3. **Autoriser le réseau dans le pare-feu Windows.** PowerShell **en administrateur** :
   ```
   New-NetFirewallRule -DisplayName "MySQL 3306 (Pressing)" -Direction Inbound -Protocol TCP -LocalPort 3306 -Action Allow -Profile Private
   ```
   Le réseau Wi‑Fi doit être classé « Privé » (pas « Public »).
4. **Vérifier que MySQL accepte le réseau.** Dans `C:\xampp\mysql\bin\my.ini`, il ne doit pas y avoir de ligne `skip-networking` active,
   et si `bind-address` est présent, il doit valoir `0.0.0.0` (pas `127.0.0.1`). Après une modification, arrêter puis relancer MySQL.
5. **Noter l'adresse du PC serveur** : dans PowerShell, `ipconfig` → **adresse IPv4** (par exemple `192.168.1.10`).
   Pour qu'elle ne change pas, la réserver dans le routeur (réservation DHCP) ou la fixer sur le PC.

> Alternative sans XAMPP : `docker compose up -d` démarre une base MariaDB (compatible MySQL) avec le fichier `docker-compose.yml`.

## 2. Sur chaque PC de l'équipe

1. Vérifier que le serveur est joignable (PowerShell) :
   ```
   Test-NetConnection 192.168.1.10 -Port 3306
   ```
   `TcpTestSucceeded : True` = c'est bon.
2. Lancer Pressing Manager. Si la base n'est pas encore configurée, la fenêtre **« Connexion à la base de données »** s'ouvre :
   - Serveur : l'adresse du PC serveur (`192.168.1.10`)
   - Port : `3306`
   - Nom de la base : `pressingmanager`
   - Utilisateur : `pressing`, et le mot de passe choisi
   - SSL : laisser décoché sur un réseau local
3. **Enregistrer et continuer** : la connexion est testée avant d'être acceptée. Le réglage est gardé dans
   `%LocalAppData%\PressingManager\appsettings.user.json`, propre à chaque PC. Pour le changer plus tard :
   **Paramètres → Connexion à la base partagée** (Tester la connexion, Enregistrer, Redémarrer).

Le bouton **Tester la connexion** crée aussi la base `pressingmanager` si elle n'existe pas encore (quand le compte en a le droit).

**Sur le PC serveur lui-même**, l'application marche sans réglage : par défaut elle vise `localhost` avec les valeurs de XAMPP
(utilisateur `root`, sans mot de passe). C'est pratique pour tester, mais pas pour travailler à plusieurs.

Variante sans interface : copier `src/PressingManager.App/appsettings.local.json.example` en `appsettings.local.json`
et y mettre la bonne adresse. **Si `appsettings.local.json` contient encore une ancienne connexion (service en ligne, PostgreSQL),
la supprimer ou la corriger.** Paramètres → Base de données affiche le serveur réellement utilisé.

## 3. Premier lancement
- Le **premier** PC qui se connecte **crée les tables** (à partir du modèle de l'application) et les comptes de départ.
  Lancer l'application une fois sur un seul PC, attendre l'ouverture, puis lancer les autres.
- Tout le monde doit utiliser **la même version de l'application**. Après un `git pull`, tout le monde met à jour.
- Les tables ne sont créées qu'une fois : si le modèle change plus tard (nouvelle colonne), une base **déjà créée** n'est pas modifiée toute seule.
  En développement, le plus simple est de supprimer la base dans phpMyAdmin (`DROP DATABASE pressingmanager;`) puis de relancer.
- Si le professeur demande des **migrations EF Core**, les générer une fois pour MySQL (les anciennes migrations PostgreSQL du dossier
  `Data/Migrations` sont vides et peuvent être supprimées) :
  ```
  dotnet tool install --global dotnet-ef
  dotnet ef migrations add InitialCreate --project src/PressingManager.Infrastructure --startup-project src/PressingManager.App --output-dir Data/Migrations
  ```
  Dès qu'il y a des migrations, l'application les applique toute seule au démarrage.

## 4. Voir les données
Sur le PC serveur : http://localhost/phpmyadmin → base `pressingmanager` → tables (`Users`, `Orders`, `Payments`, `Expenses`, `Products`...).
Par défaut, XAMPP réserve phpMyAdmin au PC serveur : c'est volontaire.

## 5. Sauvegarde et restauration
- **phpMyAdmin** : base `pressingmanager` → **Exporter** (méthode rapide, format SQL). Restauration : **Importer**.
- **Ligne de commande**, depuis n'importe quel PC avec XAMPP :
  ```
  C:\xampp\mysql\bin\mysqldump.exe -h 192.168.1.10 -u pressing -p pressingmanager > sauvegarde-pressing.sql
  C:\xampp\mysql\bin\mysql.exe -h 192.168.1.10 -u pressing -p pressingmanager < sauvegarde-pressing.sql
  ```
- **Dans l'application** (Paramètres → Sauvegarde) : export JSON de toutes les tables dans un zip, utile comme archive, mais ce n'est pas une copie restaurable.

## 6. Si la connexion échoue
| Message ou symptôme | À vérifier |
|---|---|
| `Unable to connect to any of the specified MySQL hosts` / délai dépassé | MySQL est démarré dans XAMPP ? PC serveur allumé ? Bonne adresse IP ? Pare-feu : port 3306 ouvert (profil Privé) ? `Test-NetConnection` |
| `Access denied for user` | Mauvais utilisateur ou mot de passe |
| `Host '192.168.x.x' is not allowed to connect` | Le compte a été créé pour `localhost` seulement : le recréer avec `'pressing'@'%'` (étape 2 du serveur) |
| `Unknown database` | Cliquer sur « Tester la connexion » avec un compte qui peut créer la base, ou la créer dans phpMyAdmin |
| Accents abîmés (`Ã©`) | Base créée en latin1 : la supprimer et la recréer en `utf8mb4` avant le premier lancement |
| MySQL ne démarre pas dans XAMPP | Le port 3306 est pris par un autre MySQL : l'arrêter (services Windows) ou changer le port |
| Ça marchait hier, plus aujourd'hui | L'adresse IP du serveur a changé : refaire `ipconfig` et mettre à jour dans Paramètres |

## 7. Sécurité
- Choisir un vrai mot de passe pour le compte `pressing` et le donner seulement à l'équipe. Ne jamais l'écrire dans Git :
  `appsettings.local.json` est ignoré par Git et `appsettings.user.json` est hors du dépôt.
- Pour limiter l'accès au réseau de la salle, créer le compte avec `'pressing'@'192.168.1.%'` à la place de `'%'`.
- XAMPP est un outil de développement : parfait pour ce projet, pas pour un vrai pressing connecté à Internet.
