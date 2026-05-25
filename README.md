# ChangeIP

Application Windows permettant de changer rapidement la configuration IPv4 d'une machine Windows 10 ou Windows 11.

Fonctions incluses:

- affichage de la configuration courante de l'interface selectionnee;
- changement de l'adresse IP, du masque, de la passerelle et des DNS;
- passerelle optionnelle pour les reseaux sans route par defaut;
- DNS optionnels: si le champ DNS est vide en IP statique, les DNS restent en automatique;
- DNS separes en deux champs: DNS primaire et DNS secondaire;
- masque et CIDR affiches dans deux champs separes: saisissez `255.255.255.0` ou `24`, l'autre valeur se calcule automatiquement;
- retour en DHCP;
- creation, modification, suppression et application de profils nommes;
- duplication d'un profil existant avec un nouveau nom;
- copie directe de la configuration courante d'une interface vers un nouveau profil;
- stockage des profils dans `%APPDATA%\ChangeIP\profiles.json`;
- executable avec demande automatique des droits administrateur.
- icone applicative integree a l'executable.
- themes clair, sombre et suivi automatique du theme Windows via le menu `Affichage`.

## Compilation

Depuis PowerShell:

```powershell
.\build.ps1
```

L'executable est genere ici:

```text
dist\ChangeIP.exe
```

## Utilisation

1. Lancez `dist\ChangeIP.exe`.
2. Acceptez la demande UAC administrateur.
3. Selectionnez l'interface reseau.
4. Renseignez les champs ou chargez un profil.
5. Cliquez sur `Appliquer`.

Pour repasser l'interface en attribution automatique, cochez `Utiliser DHCP pour IP et DNS`, donnez un nom au profil si vous souhaitez l'enregistrer, puis appliquez.

## Notes

Le changement d'adresse IP utilise les cmdlets Windows `NetTCPIP` et `DnsClient`. Elles sont disponibles nativement sur Windows 10 et Windows 11.
