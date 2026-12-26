# Making a NowTrax style

A style is a `.json` file in its own folder inside `styles`. Fonts are shared: they all go in `fonts`, and styles call them by file name.

    NowTrax.exe
    styles/
      neon/style.json                        (a style with one type)
      most_wanted/in_game.json, menu.json    (a style with two types)
    fonts/
      TPHero.ttf, ...

## Start here

1. Save this as `styles/mine/style.json`, next to `NowTrax.exe`.
2. Restart NowTrax and pick **My style** in the gallery.
3. Keep the settings window open and edit the file. Each time you save, the banner plays again.

```json
{
  "header": { "name": "My style", "category": "Mine", "picture": true, "color": true },
  "width": 400, "height": 90, "seconds": 5,
  "position": { "corner": "TopLeft", "x": 40, "y": 40 },

  "layers": [
    { "type": "rect", "w": 400, "h": 90, "radius": 10, "fill": "#E6101418" },
    { "id": "bar", "type": "rect", "y": 86, "w": 400, "h": 4, "fill": "accent" },
    { "type": "rect", "x": 12, "y": 12, "w": 64, "h": 64, "radius": 6, "fill": "picture" },
    { "id": "words", "type": "group", "x": 90, "layers": [
      { "type": "text", "text": "{title|upper}", "font": "TPHero.ttf", "size": 30, "color": "#FFFFFF", "y": 42, "w": 296 },
      { "type": "text", "text": "{artist}", "size": 15, "color": "#B8C0CC", "y": 66, "w": 296 }
    ] }
  ],

  "in": [
    { "target": "all", "prop": "opacity", "from": 0, "to": 1, "ms": 200 },
    { "target": "words", "prop": "x", "from": 30, "to": 0, "ms": 350, "ease": "out" },
    { "target": "bar", "prop": "w", "from": 0, "to": 400, "ms": 500, "ease": "out" }
  ],
  "out": [ { "target": "all", "prop": "opacity", "from": 1, "to": 0, "ms": 250 } ]
}
```

Good to know:

- Restart NowTrax after adding a folder or changing the `header`.
- If the file has a mistake, a box appears instead of the banner and says what is wrong. For typing mistakes it also gives the line. These messages are in Italian for now.
- You can write comments with `//`.

The rest of this page is a reference.

## Header: `header`

| Key | Meaning |
|---|---|
| `name` | name shown in the app: one text, or one per language `{ "en": "...", "it": "..." }` |
| `category` | gallery section: `Apps and Launchers`, `Consoles`, `Games`, `Default`, or a new one |
| `type` | name of the type, when the folder has more than one file. Types are picked from the **Type** menu |
| `order` | place in the section, lowest first. Among types, the lowest is the default |
| `id` | internal name, used to save settings: do not change it in existing styles. Without it, the id is `folder/file` |
| `picture`, `color` | `true` to let people choose the picture and the color in the app |

## Size, time and place

- `width` and `height` are in pixels on a screen 900 lines high. NowTrax scales the banner to other screens.
- `seconds` is how long the banner stays.
- `position.corner` is `TopLeft`, `TopCenter`, `TopRight`, `BottomLeft`, `BottomCenter` or `BottomRight`. `x` and `y` are the distances from the edges.

## Layers: `layers`

Layers are drawn in order: the first is at the back, the last in front.

| `type` | What it is | Its own keys |
|---|---|---|
| `rect` | rectangle | `w`, `h`, `radius` |
| `circle` | circle, `x` and `y` are the center | `r` |
| `ellipse` | oval | `w`, `h` |
| `path` | free shape, written as in SVG | `data` |
| `text` | line of text, `y` is the line it sits on | `text`, `font`, `size`, `weight`, `italic`, `color`, `w` (maximum width), `align`, `fit` (how much it may shrink), `lines` and `lineHeight`, `typing` |
| `outlineText` | text with an outline | as `text`, plus `stroke`, `strokeWidth`, `stretch` |
| `heavyText` | the thick text of Most Wanted | as `text`, but `y` is the top edge |
| `stretchText` | word stretched to `w` by `h` | `text`, `font`, `fill` |
| `letters` | spaced letters, which can come in one at a time | `gap`, `stretch`, `w` |
| `badge` | cover or logo in a circle | `r`, `fill` |
| `logo`, `cup` | app logo, trophy cup | `w`, `fill` |
| `pixelPicture` | cover in big pixels | `w`, `pixels` |
| `group` | holds other `layers`, which move together | `layers`, `w` and `h`, `crop`, `mirror` |
| `part` | a piece written once in `parts` and reused | `part`, `with` |

Every layer also accepts:

- **Place and look:** `x`, `y`, `opacity`, `rotate`, `scale`, `skew`, `pivot`, `shadow`, `blur`, `mask`, `clip`, `z`. Shapes also take `fill`, `stroke` and `strokeWidth`.
- **Conditions and repeats:** `if` (draw it only when true), `repeat` (how many times, with `i` = 0, 1, 2...) and `each` (repeat with these values).

Some layers are special. The best way to learn them is to open a style that uses them:

| `type` | What it does | Example |
|---|---|---|
| `ticker` | scrolling text | `carbon` |
| `led` | text on a dot display | `led` |
| `comet` | light trail | `most_wanted` |
| `wave` | sound wave | `gran_turismo_7` |
| `digits` | segment digits | `metal_gear_solid` |
| `ransom` | cut-out letters | `persona_5` |
| `chat` | message in several colors that wraps | `minecraft`, `rocket_league` |
| `clock`, `progress` | song time, and a bar that fills up | `ea_fc_26` |

## Colors

- `"#RRGGBB"`, or `"#AARRGGBB"` with the opacity in the first two digits.
- `"accent"`: the color chosen in the app, or the one from the cover. There are also `accent.text`, `accent.on` and `accent.pale`.
- `"picture"`: the cover.
- `[[0, "#000000"], [1, "#FFFFFF"]]`: gradient from top to bottom. For another direction: `{ "stops": [...], "direction": "right" }`.

## Text and calculations

- **In texts:** `{title}`, `{artist}`, `{album}`, `{app}`, `{time}` (the clock) and `{length}` (song length, like 3:45).
- **Changing a text:** add one of these after `|`, as in `{title|upper}`: `upper`, `lower`, `initials`, `end` (the last word), `start` (everything before it).
- **Calculations:** a number can be a calculation in quotes: `"right ? wide - 80 : 0"`.
- **Ready values:**
  - banner: `wide`, `high`, `seconds`
  - where the banner is: `right`, `center`, `bottom`
  - song: `hasArtist`, `hasAlbum`, `otherAlbum` (there is an album and its name differs from the song's), `songLength`, `songTime`, `title.length`
  - `name.width`: the width of a text already drawn with `"id": "name"`

## Movement: `in`, `out`, `swap`

Each line moves the layer whose `id` is in `target`. `all` is the whole banner.

- `prop`: `opacity`, `x`, `y`, `scale`, `scaleX`, `scaleY`, `rotate`, `w`, `h`, `color`, `reveal`, `revealLeft`, `revealCenter`. The last three uncover a layer that has a `clip`.
- `x` and `y` are offsets from the layer's place, so an entrance usually ends at 0.
- `from`, `to`, `ms` and `delay` (both in milliseconds). Or use `frames`: `[[0, 0], [120, 1], [200, 0.5]]`.
- `ease`: `out`, `in`, `softOut`, `softIn`, `bounce`, `sine`.
- `loop`: `true` to repeat forever, `"back"` to go back and forth.
- `stagger`: with `letters`, the delay between the first and the last.
- `swap` is optional. It changes song without closing the banner: see `most_wanted/in_game.json`.

## Fonts

Put the `.ttf` file in `fonts` and write its name in `font`. Fonts installed in Windows work too, by name: `"Segoe UI"`.
