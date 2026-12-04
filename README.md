<p align="center"><img src="branding/logo-readme.png" width="560" alt="BotBench"></p>

<p align="center"><b>Bots de test Minecraft hors ligne, pour essayer vos mods sur un serveur.</b><br>
Lanceur Windows portable : plusieurs comptes hors ligne rejoignent votre serveur de test en un clic, sans fenêtre qui vole le focus.</p>

---

BotBench crée des comptes **hors ligne** (pseudo + UUID `OfflinePlayer`, aucun compte Microsoft, aucun identifiant) et lance autant de clients Minecraft que nécessaire vers un serveur en `online-mode=false`. C'est fait pour tester des mods **Fabric, NeoForge et Forge** à plusieurs joueurs quand on est seul devant son PC.

![Interface principale](ui/captures/1280x800-main.png)

## Fonctions

- **Un seul `BotBench.exe` portable** : réglages (`BotBench.json`) et fichiers (`BotBench-data\`) restent à côté de l'exe. Rien n'est installé dans le système.
- **Serveurs** : ping (version, protocole, MOTD, joueurs, latence, mods annoncés par Forge/NeoForge), détection de la version, liste de serveurs enregistrés.
- **Profils de jeu** : version Minecraft (snapshots en option), loader (Fabric, NeoForge, Forge, vanilla) et version du loader. **Préparer** télécharge depuis les serveurs officiels ce qui manque (jar client, bibliothèques, assets, profil Fabric ou installeur NeoForge/Forge en mode client, Java si aucun Java installé ne convient). Les fichiers déjà présents sur le PC (`.minecraft`, cache Loom) sont copiés après vérification SHA-1. Chaque téléchargement est signalé.
- **Mods par profil** : glisser-déposer de `.jar`, activer/désactiver (`.jar.disabled`), copie des mods d'un serveur (sauf « serveur uniquement »).
- **Bots** : ajout, lot `Bot1..N`, renommage (l'UUID suit le pseudo), profil par bot, lancement des cochés ou de tous, délai entre lancements.
- **Sans vol de focus** : par défaut, les clients s'ouvrent sur un **bureau Windows invisible**. Sinon : fenêtres en cascade derrière les autres, ou réduites.
- **Consoles** : un onglet par bot + le journal BotBench, filtres par niveau.
- **Arrêt sûr** : BotBench n'arrête que les processus qu'il a lancés (PID + heure de démarrage, repris au redémarrage de l'appli).
- **Mod compagnon (pilotage)** : chat, commandes, état (position, dimension, vie), captures d'écran, avancer, sauter, fermer l'écran, déconnexion, depuis la barre du bas, pour un bot ou pour tous.

| | |
|---|---|
| ![Console d'un bot](ui/captures/1280x800-console.png) | ![Préparation d'un profil](ui/captures/1280x800-download.png) |
| ![Aperçu des captures des bots](ui/captures/1280x800-preview.png) | ![Réglages](ui/captures/1280x800-settings.png) |

*Captures de l'interface en mode démo (données fictives).*

## Installation

1. Téléchargez `BotBench.exe` depuis la page [Releases](../../releases).
2. Placez-le dans un dossier à vous (ex. `D:\BotBench\`) et lancez-le.

Prérequis : Windows 10 ou 11 x64 et le runtime **Microsoft Edge WebView2** (déjà présent sur Windows 10/11 à jour ; s'il manque, BotBench le signale et s'arrête). Java est trouvé sur le PC ou téléchargé dans `BotBench-data\` selon la version de Minecraft.

Le serveur testé doit être en `online-mode=false`.

## Compiler

Prérequis : **.NET 10 SDK** et, pour le mod compagnon, un **JDK 25** (Gradle Wrapper inclus).

```bat
Build.bat
```

1. Compile le mod compagnon Fabric (`companion\`, Gradle) et l'intègre à l'exe.
2. Publie `BotBench.exe` en un seul fichier (`publish\`, puis copié à la racine). L'exe est autonome si les paquets du runtime .NET sont dans le cache NuGet, sinon il utilise le .NET 10 Desktop Runtime installé.

`Lancer.bat` lance BotBench (et compile d'abord si l'exe manque).

## Interface

L'interface est en HTML/CSS/JS sans dépendance (`ui\`), affichée par WebView2 dans une fenêtre sans bordure. Elle est servie en local (`https://botbench.local/`, aucun accès réseau) depuis le dossier `ui\` à côté de l'exe s'il existe, sinon depuis la copie intégrée à l'exe. Ouvert dans un navigateur, `ui\index.html` fonctionne en **mode démo**. Le contrat page ⇄ C# est décrit dans [`ui/BRIDGE.md`](ui/BRIDGE.md).

## Mod compagnon

Mod Fabric client (Minecraft 26.1+, sans Fabric API), ajouté automatiquement au dossier mods des bots. Il écoute **uniquement sur 127.0.0.1**, au port donné par `-Dbotbench.port` (25800, 25801…), et reste inactif sans ce paramètre.

Protocole texte, une ligne par commande, une ligne de réponse : `ping`, `status`, `chat <texte>`, `cmd <commande>`, `key <forward|back|left|right|jump|sneak|sprint|attack|use> <ms>`, `look <yaw> <pitch>`, `screenshot`, `closescreen`, `disconnect`, `quit`.

Pour d'autres versions de Minecraft, déposez un compagnon compilé pour cette version dans `BotBench-data\companion\botbench-companion-<version>.jar`.

## Ligne de commande

```bat
BotBench.exe --server localhost:25565 --profile "Test" --mc 26.1.2 --loader fabric ^
             --mods "a.jar;b.jar" --launch Bot1,Bot2 --send "chat Bonjour|cmd list" ^
             --capture --stop-after 20 --snap C:\captures --exit
```

Autres options : `--ping`, `--prepare`, `--timeout N`, `--loader-version V`, `--invisible` (BotBench lui-même sur le bureau invisible), `--noactivate` (fenêtre affichée sans prendre le focus), `--devtools`. `--snap` enregistre des captures de l'interface.

## Limites

- Serveurs en `online-mode=false` uniquement : c'est le but, jamais de compte Microsoft.
- Compagnon intégré : Fabric 26.1+ seulement. NeoForge, Forge et les anciennes versions se lancent sans pilotage.
- Forge/NeoForge : installeur officiel exécuté en mode client ; versions très anciennes (avant 1.13) non garanties.

## Structure

```
src\          application C# (.NET 10, WinForms + WebView2)
ui\           interface HTML (index.html, css, js, assets, polices) + BRIDGE.md
companion\    mod compagnon Fabric (Gradle)
branding\     logo, icône, bannière et scripts de génération
Build.bat     compilation complète
Lancer.bat    lancement
```

## Licences et mentions

- Code de BotBench (application, interface, mod compagnon, scripts) : **licence MIT**, © 2026 Wantre (voir [`LICENSE`](LICENSE)).
- Polices : **Bricolage Grotesque** et **JetBrains Mono**, SIL Open Font License 1.1 (`ui/fonts/OFL-*.txt`).
- Logo, icônes et illustrations : créés pour BotBench (voir `branding/README-branding.md`).
- **Aucun asset Mojang** n'est inclus dans ce dépôt ni dans l'exe : le jeu, ses bibliothèques et ses assets sont téléchargés par l'utilisateur depuis les serveurs officiels au moment de la préparation d'un profil.
- BotBench n'est pas affilié à Mojang ni à Microsoft. Minecraft est une marque de Mojang Synergies AB.
