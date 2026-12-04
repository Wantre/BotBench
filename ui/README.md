# BotBench, interface HTML

Interface complète de BotBench en HTML, CSS et JavaScript sans dépendance. Elle s'ouvre directement (`index.html` en `file://`, mode démo) et s'embarque dans BotBench via WebView2. Aucune requête réseau, aucun CDN : polices, icônes et illustrations sont dans le dossier.

## Ouvrir la maquette
Double-cliquez `index.html` (Edge ou Chrome). Sans WebView2, `js/demo.js` simule l'hôte : bots qui se lancent, ping, préparation avec progression, captures, glisser-déposer de .jar, dialogues. Le badge « Mode démo » le signale dans la barre de titre.

## Arborescence
```
index.html            structure de tous les écrans (barre de titre, menus, barre d'outils, panneaux, consoles, pilotage)
css/tokens.css        jetons : couleurs, typo, espaces, rayons, mouvement, polices @font-face
css/app.css           composants et états (survol, actif, focus, désactivé, erreur, chargement, vide)
js/icons.js           sprite des 60 icônes originales (injecté au chargement)
js/bridge.js          pont window.botbench (send / on), catalogue des actions et événements
js/demo.js            hôte factice, chargé seulement hors WebView2
js/ui.js              composants : barre de menus, menus, sélecteurs, combobox, dialogues, infobulles, toasts, séparateurs
js/app.js             état, rendu, commandes, raccourcis clavier
fonts/                Bricolage Grotesque et JetBrains Mono (woff2 variables) + licences SIL OFL 1.1
assets/               illustrations SVG originales (blocs voxel, bot pixel, torche, caisse, logo) + icons.svg
BRIDGE.md             contrat complet du pont + exemple C#
captures/             captures 1280×800 et 1024×688
```

## Intégrer dans BotBench (WebView2)
1. Copier ce dossier à côté de `BotBench.exe` (par ex. `ui\`).
2. `FormBorderStyle = None`, un contrôle `WebView2` en `Dock = Fill`, `SetVirtualHostNameToFolderMapping("botbench.local", …\ui)`, puis `Navigate("https://botbench.local/index.html")`.
3. Activer `IsNonClientRegionSupportEnabled` : la barre de titre (`-webkit-app-region: drag`, attribut `data-drag`) devient déplaçable nativement.
4. Brancher `WebMessageReceived` sur les méthodes existantes de `MainForm*.cs` et pousser les événements avec `PostWebMessageAsJson`. Tout est décrit dans `BRIDGE.md`, avec la méthode C# correspondante pour chaque action.

Les `MessageBox` et `Prompt` deviennent inutiles : la page affiche ses propres dialogues (ajout, lot, renommage, suppression à trois choix, profils, enregistrement du serveur, retrait de mods) et envoie le résultat final. L'hôte garde `OpenFileDialog` et `FolderBrowserDialog` (`mods.browse`, `mods.copyFromServer`, `settings.browseJava`). Ses questions passent par l'événement `confirm`.

## Raccourcis
F5 ping, Ctrl+D détecter la version, Ctrl+N ajouter un bot, Ctrl+Maj+N lot, F2 renommer, Suppr supprimer, Ctrl+A tout cocher, Ctrl+Entrée lancer les cochés, Ctrl+Maj+Entrée lancer tous, Ctrl+. arrêter la sélection, Ctrl+Maj+. arrêter tout, Ctrl+P préparer, Ctrl+O ajouter des .jar, Ctrl+S enregistrer les réglages, Ctrl+1/2/3 onglets, Ctrl+J consoles, Ctrl+L champ de pilotage, F1 aide, Alt ou F10 barre de menus. Dans les listes : flèches, Espace pour cocher, Entrée pour ouvrir la console du bot, Maj+F10 pour le menu contextuel.

## Thème « Forge de nuit »
Charbon `#0B0705` → crème `#FFF2DF` (identité Wantre), braise `#FF7A33` réservée à l'action principale, au focus et aux onglets actifs. Quatre couleurs d'état seulement : mousse (en jeu), ambre (lancement), lapis (menu), grenat (erreur, crash). Typo Bricolage Grotesque pour l'interface, JetBrains Mono pour ce qui se lit comme une machine (adresses, PID, ports, positions, journaux). Décors voxel dessinés pour BotBench : un bloc de charbon à braise déborde du coin du panneau Bots, un petit bot pixel est posé sur la ligne des onglets, une torche est fixée au bord des consoles, une pile de minerai sort du coin de la zone des mods. Ils ne reçoivent aucun clic et ne recouvrent aucun contrôle (vérifié à 1280×800 et 1024×688). Aucun asset Mojang.

## Accessibilité
Contrastes AA mesurés (texte secondaire 6,8:1, horodatage 4,9:1, texte sur braise 7,2:1), focus visible partout, navigation clavier complète (menubar ARIA, menus, listbox, radiogroups, grilles avec `aria-activedescendant`), libellés conservés pour les lecteurs d'écran quand la largeur masque le texte des boutons, `prefers-reduced-motion` respecté (CSS de l’app et media query interne des SVG animés), dialogues natifs `<dialog>` avec piège de focus.

## Licences
Polices : SIL Open Font License 1.1 (`fonts/OFL-*.txt`), récupérées depuis le dépôt google/fonts. Icônes et illustrations : créées pour BotBench.
