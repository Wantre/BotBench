# Pont JS ⇄ C# de BotBench

Tout passe par un seul objet : `window.botbench` (défini dans `js/bridge.js`).

| Sens | Côté page | Côté C# (WebView2) |
|---|---|---|
| Page → hôte | `botbench.send({ action, ...payload })` | `CoreWebView2.WebMessageReceived` (JSON : `e.WebMessageAsJson`) |
| Hôte → page | `botbench.on(event, handler)` | `CoreWebView2.PostWebMessageAsJson("{\"event\":\"…\",\"data\":{…}}")` |

- Format sortant : un objet plat `{ "action": "bot.launch", "names": ["Bot1"], "companion": true }`.
- Format entrant : toujours `{ "event": "<nom>", "data": { … } }`. Un message sans `event` est ignoré.
- Sans `window.chrome.webview` (fichier ouvert dans un navigateur), `js/demo.js` joue l'hôte avec des données factices et le badge « Mode démo » s'affiche. Dans WebView2, le simulateur ne se charge pas : rien à désactiver.
- La page ne garde aucune donnée persistante. La source de vérité reste `BotBench.json` côté C#. Après chaque changement, renvoyez l'événement concerné (`bots`, `mods`, `profiles`…).
- Les heures (`time`) sont déjà formatées par l'hôte (`HH:mm:ss`, heure locale).
- `target` vaut `"*"` pour « Tous », sinon le pseudo d'un bot (même sémantique que `Targets()` dans `MainForm.Run.cs`).

---

## 1. Actions sortantes (page → C#)

Correspondance avec le code actuel : la colonne « C# » indique la méthode de `MainForm*.cs` à appeler.

### Application et fenêtre
| Action | Payload | Exemple | C# |
|---|---|---|---|
| `app.ready` | — | `{"action":"app.ready"}` | Page chargée : envoyer `state`, puis l'historique du journal (`log`) et les `bot.status`. |
| `window.minimize` | — | `{"action":"window.minimize"}` | `WindowState = Minimized` |
| `window.maximize` | — | `{"action":"window.maximize"}` | Bascule Maximized/Normal, puis `window.state` |
| `window.close` | — | `{"action":"window.close"}` | `Close()` (passe par `OnClosing` : voir `confirm`) |
| `window.dragStart` | — | `{"action":"window.dragStart"}` | Repli si `IsNonClientRegionSupportEnabled` n'est pas actif : `ReleaseCapture(); SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0)` |

### Serveur
| Action | Payload | Exemple | C# |
|---|---|---|---|
| `server.select` | `address` | `{"action":"server.select","address":"localhost:25565"}` | `cbServer.SelectedIndexChanged` (applique le profil conseillé, log) |
| `server.ping` | `address` | `{"action":"server.ping","address":"localhost:25565"}` | `DoPing()` |
| `server.detect` | `address`, `profile` | `{"action":"server.detect","address":"localhost:25565","profile":"Fabric 26.1.2"}` | `DoPing(detect: true)` |
| `server.save` | `address`, `name`, `profile` | `{"action":"server.save","address":"localhost:25565","name":"Local","profile":"Fabric 26.1.2"}` | `SaveServer()` (le nom vient du dialogue HTML, plus de `Prompt`) |
| `server.remove` | `address` | `{"action":"server.remove","address":"test.lan:25599"}` | `DeleteServer()` |

### Comptes bots
| Action | Payload | Exemple | C# |
|---|---|---|---|
| `bot.add` | `name` | `{"action":"bot.add","name":"Bot6"}` | `AddBot()` sans `Prompt` ; refuser via `error` si pseudo invalide ou pris |
| `bot.batch` | `prefix`, `count` | `{"action":"bot.batch","prefix":"Bot","count":8}` | `AddBatch()` (saute les existants) |
| `bot.rename` | `name`, `newName` | `{"action":"bot.rename","name":"Bot4","newName":"Scout_4"}` | `RenameBot()` |
| `bot.delete` | `names[]`, `deleteFolders` | `{"action":"bot.delete","names":["Bot5","Bot6"],"deleteFolders":true}` | `DeleteBots()` : `deleteFolders` remplace le Oui/Non du MessageBox |
| `bot.assignProfile` | `names[]`, `profile` | `{"action":"bot.assignProfile","names":["Bot2"],"profile":"NeoForge 21.11"}` | `AssignProfile()` |
| `bot.openFolder` | `name` | `{"action":"bot.openFolder","name":"Bot1"}` | `OpenFolder(Paths.BotDir(b))` |
| `bot.launch` | `names[]`, `companion` | `{"action":"bot.launch","names":["Bot4"],"companion":true}` | `LaunchBots(...)` (cochés, sinon sélection : déjà résolu par la page) |
| `bot.launchAll` | `companion` | `{"action":"bot.launchAll","companion":true}` | `LaunchBots(S.Bots)` |
| `bot.stop` | `names[]` | `{"action":"bot.stop","names":["Bot2"]}` | `StopBots(...)` (sélection + cochés) |
| `bot.stopAll` | — | `{"action":"bot.stopAll"}` | `StopBots(S.Bots)` |
| `bot.setCompanion` | `enabled` | `{"action":"bot.setCompanion","enabled":false}` | `chkCompanion.Checked` |

### Profil de jeu et versions
| Action | Payload | Exemple | C# |
|---|---|---|---|
| `profile.select` | `name` | `{"action":"profile.select","name":"Fabric 26.1.2"}` | `cbProfile.SelectedItem` → `ProfileToUi()`, renvoyer `mods` + `versions.loader` |
| `profile.new` | `name` | `{"action":"profile.new","name":"Fabric 26.1.2"}` | `NewProfile()` |
| `profile.rename` | `name`, `newName` | `{"action":"profile.rename","name":"Profil 4","newName":"Forge test"}` | `RenameProfile()` |
| `profile.delete` | `name` | `{"action":"profile.delete","name":"Forge test"}` | `DeleteProfile()` (confirmation déjà faite par la page) |
| `profile.update` | `name`, `mcVersion`, `loader`, `loaderVersion` | `{"action":"profile.update","name":"Fabric 26.1.2","mcVersion":"26.1.2","loader":"fabric","loaderVersion":"0.19.5"}` | `UiToProfile()` ; `loader` ∈ `fabric`, `neoforge`, `forge`, `vanilla` ; `loaderVersion` vide = dernière stable |
| `profile.prepare` | `name` | `{"action":"profile.prepare","name":"Fabric 26.1.2"}` | `PrepareSelectedProfile()` → `download.progress`, puis `download.done` |
| `versions.refresh` | `snapshots` | `{"action":"versions.refresh","snapshots":true}` | `chkSnap` → `RefreshVersionsAsync()` → `versions.mc` |
| `versions.loader` | `mc`, `loader` | `{"action":"versions.loader","mc":"26.1.2","loader":"fabric"}` | `RefreshLoaderVersions()` → `versions.loader` |

### Mods du profil
| Action | Payload | Exemple | C# |
|---|---|---|---|
| `mods.browse` | `profile` | `{"action":"mods.browse","profile":"Fabric 26.1.2"}` | `BrowseMods()` (OpenFileDialog natif) |
| `mods.drop` | `profile`, `files[]` (`name`, `size`) + objets `File` joints | `{"action":"mods.drop","profile":"Fabric 26.1.2","files":[{"name":"lithium-fabric-0.17.2+mc26.1.2.jar","size":831488}]}` | `AddModFiles(paths)` : chemins lus dans `e.AdditionalObjects` (voir §3) |
| `mods.toggle` | `profile`, `file`, `enabled` | `{"action":"mods.toggle","profile":"Fabric 26.1.2","file":"modmenu-17.0.1.jar","enabled":false}` | `OnModChecked` (renomme en `.jar.disabled`) |
| `mods.remove` | `profile`, `files[]` | `{"action":"mods.remove","profile":"Fabric 26.1.2","files":["modmenu-17.0.1.jar"]}` | `RemoveMods()` (confirmation déjà faite) |
| `mods.copyFromServer` | `profile` | `{"action":"mods.copyFromServer","profile":"Fabric 26.1.2"}` | `CopyServerMods()` (FolderBrowserDialog natif) |
| `mods.openFolder` | `profile` | `{"action":"mods.openFolder","profile":"Fabric 26.1.2"}` | `OpenFolder(Paths.ProfileMods(p))` |
| `mods.refresh` | `profile` | `{"action":"mods.refresh","profile":"Fabric 26.1.2"}` | `RefreshMods()` |

`file` est toujours le nom sans le suffixe `.disabled`.

### Réglages
| Action | Payload | Exemple | C# |
|---|---|---|---|
| `settings.save` | `settings` (objet `Settings` partiel) | voir ci-dessous | `UiToSettings(); S.Save()` puis renvoyer `settings` |
| `settings.browseJava` | — | `{"action":"settings.browseJava"}` | OpenFileDialog `java.exe;javaw.exe` → `settings.javaPicked` |
| `settings.openData` | — | `{"action":"settings.openData"}` | `OpenFolder(Paths.Data)` |

```json
{"action":"settings.save","settings":{"HiddenDesktop":true,"Minimized":false,"Cascade":true,"CascadeStep":40,"NoFocusSteal":true,
 "Width":854,"Height":480,"RamMb":2048,"LaunchDelaySec":3,"LightOptions":true,"CompanionPortBase":25800,
 "UseSystemJava":true,"JavaOverride":"","ExtraJvmArgs":"","ReuseLocalFiles":true,"ShowSnapshots":false}}
```
Les noms de champs sont ceux de la classe `Settings` (`Settings.cs`) : désérialisation directe possible. Bornes validées côté page, identiques aux `NumericUpDown` : RamMb 512–32768, Width 320–3840, Height 240–2160, CascadeStep 0–400, LaunchDelaySec 0–120, CompanionPortBase 1025–64000.

### Pilotage (compagnon)
| Action | Payload | Exemple | C# (`SendFromUi` / `SendRaw`) |
|---|---|---|---|
| `control.chat` | `target`, `text` | `{"action":"control.chat","target":"*","text":"bonjour"}` | `chat` |
| `control.command` | `target`, `command` (sans `/`) | `{"action":"control.command","target":"Bot1","command":"time set day"}` | `cmd` |
| `control.status` | `target` | `{"action":"control.status","target":"*"}` | `status` |
| `control.screenshot` | `target` | `{"action":"control.screenshot","target":"Bot2"}` | `screenshot` → `preview` |
| `control.forward` | `target`, `ms` | `{"action":"control.forward","target":"*","ms":1000}` | `key forward 1000` |
| `control.jump` | `target`, `ms` | `{"action":"control.jump","target":"*","ms":300}` | `key jump 300` |
| `control.closeScreen` | `target` | `{"action":"control.closeScreen","target":"Bot3"}` | `closescreen` |
| `control.disconnect` | `target` | `{"action":"control.disconnect","target":"Bot3"}` | `disconnect` |

### Divers
| Action | Payload | Exemple | C# |
|---|---|---|---|
| `log.clear` | `tab` (`""` = journal) | `{"action":"log.clear","tab":"Bot1"}` | Optionnel : vider le tampon de la console côté hôte |
| `confirm.reply` | `id`, `choice` | `{"action":"confirm.reply","id":"close-1","choice":"stop"}` | Réponse à un événement `confirm` |

Copier la console, filtrer, changer d'onglet, cocher et sélectionner restent locaux à la page : aucun message.

---

## 2. Événements entrants (C# → page)

| Événement | `data` | Quand |
|---|---|---|
| `state` | instantané complet (voir exemple) | Réponse à `app.ready`, ou après un gros changement |
| `servers` | `servers[]` (`name`, `address`, `profile`), `current` | Après `server.save` / `server.remove` |
| `server.status` | `address`, `state` (`idle`, `pinging`, `online`, `error`), et si `online` : `version`, `protocol`, `online`, `max`, `latencyMs`, `motd`, `loader`, `mods[]` ; si `error` : `error` | Début et fin de chaque ping |
| `bots` | `bots[]` (`name`, `uuid`, `profile`, `folder`) | Après ajout, lot, renommage, suppression, profil appliqué |
| `bot.status` | `name`, `status` (texte C# tel quel), `kind` (`off`, `starting`, `menu`, `ingame`, `crash`), `pid`, `port`, `position` (`x`,`y`,`z`,`dim`,`health`) ou `null` | À chaque `UpdateBotRows()` / `PollStatus()` qui change quelque chose |
| `log` | `tab` (`""` = journal, sinon pseudo), `time`, `level` (`info`, `ok`, `warn`, `error`, `cmd`), `text` | Chaque ligne (`FlushLogs()`) ; plusieurs lignes = plusieurs messages |
| `profiles` | `profiles[]` (`name`, `mcVersion`, `loader`, `loaderVersion`), `current` | Après sélection, création, renommage, suppression |
| `profile` | un profil | Après `server.detect` qui modifie version ou loader |
| `versions.mc` | `versions[]`, `snapshots` | Après `versions.refresh` |
| `versions.loader` | `mc`, `loader`, `versions[]` (la plus récente en premier) | Après `versions.loader`, `profile.select` |
| `download.progress` | `done`, `total`, `label`, `file` | Pendant `profile.prepare` (`ShowProgress`) |
| `download.done` | `ok`, `message`, `flagged[]` (`level` `warn`/`error`, `text`) | Fin de préparation ; `flagged` = téléchargements signalés (miroir, copie locale, échec de hash, mod serveur uniquement…) |
| `mods` | `profile`, `mods[]` (`file`, `name`, `version`, `loader`, `sizeKb`, `enabled`, `flag?`, `isNew?`) | Après toute action `mods.*` et `profile.select` |
| `settings` | objet `Settings` | Après `settings.save` (affiche « Réglages enregistrés ») |
| `settings.javaPicked` | `path` | Après `settings.browseJava` |
| `preview` | `bot`, `image` (data URL PNG ou URL `https://botbench.local/…`), `path`, `time` | Capture reçue du compagnon |
| `status` | `text` | Texte de la barre d'état (`stLabel`) |
| `busy` | `busy` | Opération longue en cours (`busy` de MainForm) : bloque « Préparer » |
| `toast` | `level` (`ok`, `info`, `warn`, `error`), `text` | Notification courte |
| `error` | `message`, `context?` (nom de l'action) | Remplace les `MessageBox.Show(e.Message)` : toast + ligne d'erreur au journal |
| `confirm` | `id`, `title`, `message`, `buttons[]` (`id`, `label`, `kind?` `primary`/`danger`) | Questions posées par l'hôte : fermeture avec bots actifs, fenêtre Minecraft étrangère au lancement |
| `window.state` | `maximized` | Après agrandir / restaurer |

Exemple `state` :
```json
{"event":"state","data":{
  "root":"C:\\BotBench",
  "settings":{"RamMb":2048,"Width":854,"Height":480,"HiddenDesktop":true,"ShowSnapshots":false,"CompanionPortBase":25800},
  "servers":[{"name":"Local","address":"localhost:25565","profile":"Fabric 26.1.2"}],
  "currentServer":"localhost:25565","companion":true,
  "bots":[{"name":"Bot1","uuid":"…","profile":"Fabric 26.1.2","folder":"Bot1"}],
  "profiles":[{"name":"Fabric 26.1.2","mcVersion":"26.1.2","loader":"fabric","loaderVersion":"0.19.5"}],
  "currentProfile":"Fabric 26.1.2",
  "versions":{"mc":["26.1.2","26.1.1","1.21.11"]}}}
```

Exemple `bot.status` :
```json
{"event":"bot.status","data":{"name":"Bot1","status":"en jeu","kind":"ingame","pid":18452,"port":25801,
 "position":{"x":128,"y":64,"z":-42,"dim":"overworld","health":20}}}
```
Correspondance de `kind` avec `BotRunner.Status` : `"—"`/`"arrêté"` → `off` ; `"lancement…"`, `"démarrage"`, `"repris…"` → `starting` ; `"menu (…)"`, `"hors partie"` → `menu` ; `"en jeu"` → `ingame` ; `"CRASH…"` → `crash`.

Exemple `confirm` pour la fermeture (remplace le MessageBox de `OnClosing`) :
```json
{"event":"confirm","data":{"id":"close-1","title":"Fermer BotBench","message":"3 bot(s) tournent encore.",
 "buttons":[{"id":"stop","label":"Les arrêter et fermer","kind":"danger"},{"id":"keep","label":"Les laisser tourner"},{"id":"cancel","label":"Annuler"}]}}
```
La page répond `{"action":"confirm.reply","id":"close-1","choice":"stop"}` (`"cancel"` si Échap).

---

## 3. Glisser-déposer de fichiers

La zone des mods reçoit de vrais fichiers. Sous WebView2, la page appelle
`chrome.webview.postMessageWithAdditionalObjects(message, files)` : les `File` arrivent côté C# en `CoreWebView2File` avec leur chemin complet.

```csharp
if (msg.action == "mods.drop" && e.AdditionalObjects is { } objs)
{
    var paths = objs.OfType<CoreWebView2File>().Select(f => f.Path).ToArray();
    AddModFiles(paths);   // même méthode que lvMods.DragDrop
}
```
Les fichiers qui ne finissent pas par `.jar` sont refusés côté page (avertissement), mais vérifiez quand même.

---

## 4. Intégration minimale (C#, WinForms .NET 10)

```csharp
// using Microsoft.Web.WebView2.Core; using Microsoft.Web.WebView2.WinForms; using System.Text.Json;
FormBorderStyle = FormBorderStyle.None;                  // la page dessine barre de titre et contrôles
var web = new WebView2 { Dock = DockStyle.Fill };
Controls.Add(web);
await web.EnsureCoreWebView2Async();
var core = web.CoreWebView2;
core.Settings.IsNonClientRegionSupportEnabled = true;    // zones -webkit-app-region: drag = barre de titre native
core.Settings.AreDefaultContextMenusEnabled = false;     // la page a son menu contextuel
core.Settings.AreBrowserAcceleratorKeysEnabled = false;  // F5, Ctrl+P… vont à la page
core.SetVirtualHostNameToFolderMapping("botbench.local", Path.Combine(Paths.Root, "ui"), CoreWebView2HostResourceAccessKind.Allow);

core.WebMessageReceived += async (_, e) =>
{
    using var doc = JsonDocument.Parse(e.WebMessageAsJson);
    var m = doc.RootElement;
    switch (m.GetProperty("action").GetString())
    {
        case "app.ready": Post("state", BuildState()); break;
        case "server.ping": await DoPing(m.GetProperty("address").GetString()!); break;
        case "bot.launch": await LaunchBots(Names(m)); break;
        case "window.minimize": WindowState = FormWindowState.Minimized; break;
        case "window.maximize":
            WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
            Post("window.state", new { maximized = WindowState == FormWindowState.Maximized }); break;
        case "window.close": Close(); break;
        // … une branche par action du §1
    }
};
core.Navigate("https://botbench.local/index.html");

void Post(string evt, object data) =>
    BeginInvoke(() => web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { @event = evt, data })));

// Exemple : la file des journaux (FlushLogs) devient
// foreach (var (tab, line) in batch) Post("log", new { tab, time = DateTime.Now.ToString("HH:mm:ss"), level = Level(line), text = line });
```

`Level(line)` peut reprendre les marqueurs déjà présents : `ERREUR`/`CRASH`/`/ERROR]` → `error`, `/WARN]`/« non disponible » → `warn`, `✔`/`▶`/« prêt » → `ok`, chat et commandes envoyés → `cmd`, sinon `info`.

Avec `IsNonClientRegionSupportEnabled`, déplacer, double-cliquer pour agrandir et Aero Snap fonctionnent sur la barre de titre. Sans cette option, la page envoie `window.dragStart` au clic gauche dans la zone `data-drag`. Pour redimensionner une fenêtre sans bordure, gardez `WM_NCHITTEST` sur un liseré de 6 px autour de la fenêtre (`HTLEFT`, `HTBOTTOMRIGHT`…).
