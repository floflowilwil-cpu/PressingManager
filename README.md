# Pressing Manager
Application Windows de gestion d'un pressing. C#, WPF, MySQL avec XAMPP (base partagée sur le réseau local, pas de SQLite), EF Core. La base est hébergée sur un PC du réseau local, pas en ligne : voir docs/BASE-PARTAGEE-RESEAU-LOCAL.md (installation de XAMPP, connexion des postes, dépannage).

## Interface (thème commun)
- Tous les styles (barres de défilement fines et arrondies, boutons, champs, listes déroulantes, tableaux, icônes) sont dans `src/PressingManager.App/Resources/Theme.xaml`, chargé par `App.xaml`. Ils s'appliquent automatiquement à tous les écrans.
- Boutons : `Style="{StaticResource BtnPrimary}"` (bleu), `BtnLight` (blanc), `BtnDanger` (rouge). Cartes : `CardPanel`. Étiquettes de champ : `FieldLabel`.
- Modèle d'écran : l'onglet Statistiques (pastille marine + icône turquoise, cartes blanches arrondies). Pour ajouter un onglet : une icône `Geometry` dans `Theme.xaml`, un `RadioButton` dans `DashboardWindow.xaml` (style `NavItem`) et une zone `ContentControl`.
- Onglet Paramètres : `Views/SettingsView.xaml` (compte, langue, thème clair/sombre, mot de passe, déconnexion, à propos).
- Onglet Utilisateurs (administrateur) : `Views/UserManagementView.xaml` (recherche, création, modification, activation, mot de passe, code de récupération, suppression).
- Thème clair/sombre : palettes dans `Resources/Themes/Light.xaml` et `Dark.xaml`, échange à chaud par `Services/ThemeService.cs`. Dans les écrans, utiliser `{DynamicResource ThemeSurface}`, `ThemeText`, `ThemeMuted`, `ThemeLine`... plutôt qu'une couleur écrite en dur.
- E-mail (SMTP) et Mobile Money (Campay) ne sont plus dans Paramètres : ils se configurent hors de l'interface (fichier `%LocalAppData%\PressingManager\integrations.json`, lu par `JsonIntegrationSettingsStore`).

## Ticket de dépôt, recherche et sauvegarde
- Onglet Commandes : bouton « Imprimer le ticket de dépôt » (PDF 80 mm avec QR code du numéro de commande, `OrderTicketPdfBuilder`). La recherche porte sur toutes les commandes (numéro, #id, client, téléphone).
- Paramètres > Sauvegarde (administrateur) : `IBackupService` / `BackupService`. Export JSON de toutes les tables de la base MySQL dans un zip (archive) ; pour une copie complète restaurable, utiliser phpMyAdmin (Exporter) ou `mysqldump` (voir docs/BASE-PARTAGEE-RESEAU-LOCAL.md).
