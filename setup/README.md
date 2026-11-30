# Setup - Pressing Manager

Genere l'installateur Windows (`PressingManager-Setup-X.Y.Z.exe`).

## Prerequis
- SDK .NET (celui du projet)
- [Inno Setup 6.3+](https://jrsoftware.org/isdl.php)

## Generer le setup
Depuis la racine du depot :

    setup\build-setup.bat 1.0.0

Resultat : `setup\Output\PressingManager-Setup-1.0.0.exe`

## Notes
- Publication self-contained win-x64 : le PC cible n'a pas besoin d'installer .NET.
- Installation par utilisateur par defaut (`%LocalAppData%\Programs\Pressing Manager`).
- Le fichier `.db` n'est jamais embarque : il est cree au premier lancement (migrations EF Core).
- La desinstallation ne supprime pas la base de donnees de l'utilisateur.
- Ne jamais modifier l'`AppId` du fichier `.iss`.
