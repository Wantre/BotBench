# BotBench — identité visuelle (logo)

Logo « **Tête-bloc sur l’établi** » : un cube isométrique à visière braise (la tête d’un bot, antenne comprise) posé sur un banc de voxels (« bench »). Dessiné à la main en SVG, formes géométriques uniquement. Aucun asset, logo, texture ou police Mojang / Minecraft. BotBench n’est pas affilié à Mojang ni à Microsoft.

## Fichiers

| Fichier | Usage |
|---|---|
| `logo-mark.svg` | Symbole seul, couleur, 256×256. À partir de 48 px. |
| `logo-mark-small.svg` | Symbole simplifié (cube + visière, sans banc ni antenne) pour 16 à 32 px. |
| `logo-mono-small.svg` | Version une couleur simplifiée pour 16 à 32 px. |
| `logo-mono.svg` | Symbole une couleur (crème `#FFF2DF`) sur transparent, pour fonds sombres. Autre couleur : remplacer le `fill` du `<path>`. |
| `logo-full.svg` | Logo complet : symbole + « BotBench » (texte en tracés, aucune police requise). « Bot » crème, « Bench » braise. Pour fonds sombres. |
| `logo-full-mono.svg` | Logo complet une couleur (crème). |
| `logo-wordmark.svg` | Mot seul, deux tons. |
| `png/logo-{16,24,32,48,64,128,256,512,1024}.png` | Symbole, fond transparent. 16, 24 et 32 px utilisent la version simplifiée. |
| `botbench.ico` | Icône Windows multi-tailles : 16, 24, 32, 48 (BMP 32 bits) et 64, 128, 256 (PNG). 16 à 32 px = version simplifiée. |
| `banner-github.png` | 1280×640, aperçu social du dépôt (Settings → General → Social preview). |
| `logo-readme.png` (+ `logo-readme@2x.png`) | Logo complet 800 px sur plaque charbon arrondie : lisible sur fond GitHub clair et sombre. |
| `board.png` | Planche de présentation. |
| `concepts/` | Les trois pistes explorées et leur vue d’ensemble. |
| `source/` | Scripts de génération (Python + fontTools + shapely, rendu Playwright). |

## Couleurs

| Nom | HEX | Rôle |
|---|---|---|
| Charbon | `#0B0705` | Fond, contour du symbole |
| Crème | `#FFF2DF` | Dessus du cube, « Bot » |
| Braise | `#FF7A33` | Visière, antenne, « Bench » (seule couleur vive) |
| Sable | `#D9BE97` | Face gauche du cube, tige d’antenne |
| Bois | `#A68866` | Face droite du cube, côté gauche du banc |
| Écorce | `#7A5F45` | Côté droit du banc |
| Dessus de banc | `#EAD3B2` | Plateau |

Les tons sable, bois et écorce sont des déclinaisons de la crème pour donner le volume : l’identité reste charbon / crème / braise.

## Règles d’usage

- Fond sombre : `logo-mark.svg` et `logo-full.svg` tels quels. Le contour charbon du symbole disparaît sur le fond et le garde lisible sur fond clair.
- Fond clair : le logo complet (« Bot » en crème) ne se pose pas directement. Utiliser `logo-readme.png` (plaque charbon) ou une plaque charbon avec marge.
- Taille minimale : symbole complet 48 px ; en dessous, `logo-mark-small.svg`. Logo complet : 24 px de haut minimum.
- Zone de protection : un quart de la largeur du symbole autour du logo.
- Ne pas déformer, pivoter, recolorer les visières, ajouter d’ombre ou d’effet.
- Typographie : Bricolage Grotesque (OFL, `ui/fonts/`), graisse 700, déjà vectorisée dans les logos.

## Intégration WinForms (.NET 10)

1. Copier `botbench.ico` à la racine du projet (à côté du `.csproj`) puis, dans le `.csproj` :

```xml
<PropertyGroup>
  <ApplicationIcon>botbench.ico</ApplicationIcon>
</PropertyGroup>
```

   L’exe portable, l’Explorateur et la barre des tâches prennent alors l’icône.

2. Icône de la fenêtre (`MainForm` constructeur ou `Load`) :

```csharp
this.Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
```

   Variante sans dépendre du chemin de l’exe : ajouter `<EmbeddedResource Include="botbench.ico" LogicalName="botbench.ico" />` au `.csproj`, puis :

```csharp
using var s = typeof(MainForm).Assembly.GetManifestResourceStream("botbench.ico")!;
this.Icon = new Icon(s, SystemInformation.SmallIconSize);
```

3. Barre de titre de l’UI HTML : `ui/assets/logo.svg` est déjà remplacé par `logo-mark-small.svg` (sans `<title>`, `aria-hidden`, affiché à 22 px dans `index.html`). Pour un autre usage, reprendre `logo-mark.svg`.

4. README du dépôt :

```html
<p align="center"><img src="docs/logo-readme.png" width="560" alt="BotBench"></p>
```

   Déposer `banner-github.png` dans Settings → General → Social preview (GitHub n’a pas d’API pour cela).

## Limites connues

- 16 px : le symbole se réduit au cube, à sa visière et à ses trois faces ; le banc et l’antenne n’apparaissent qu’à partir de 48 px.
- Le logo complet fait 4,6:1 : à très petite hauteur, préférer le symbole seul.
- Sept teintes au total dans le symbole, mais trois familles (charbon, crème, braise).
- Aucune recherche d’antériorité n’a été faite : à vérifier avant un dépôt de marque.
