# SvgView

Rychlý minimalistický prohlížeč **SVG** souborů pro Windows 11 (i 10). Bez webového prohlížeče, bez instalace — jeden samostatný EXE soubor.

Vykresluje SVG s plným vzhledem (výplně i čáry). Na rozdíl od Inkscape se otevře okamžitě a nezobrazuje jen obrysy.

## Funkce
- okamžité otevření souboru `.svg` / `.svgz`
- přizpůsobení oknu, zoom kolečkem myši, posun táhnutím
- přetažení souboru do okna (drag & drop)
- režim „Jen obrysy" (zobrazí pouze čáry bez výplní)
- tlačítko „Nastavit jako výchozí" pro otevření výchozích aplikací Windows
- klávesové zkratky

## Stažení
Nejnovější EXE najdeš v sekci [Releases](../../releases). Stáhni `SvgView.exe` a spusť — nic se neinstaluje.

## Použití
1. Stáhni `SvgView.exe`.
2. Otevři jím libovolný `.svg` soubor (nebo soubor přetáhni do okna).
3. Pro nastavení jako výchozí prohlížeč klikni v aplikaci na „Nastavit jako výchozí".

## Ovládání
| Akce | Myš / klávesa |
| --- | --- |
| Otevřít | `Ctrl+O` nebo tlačítko |
| Přizpůsobit oknu | `Ctrl+0` |
| Zoom + / − | kolečko myši, `Ctrl+ +` / `Ctrl+ −` |
| 1:1 | `Ctrl+1` |
| Posun | táhni levým tlačítkem myši |

## Sestavení ze zdrojáků
Vyžaduje [.NET 8 SDK](https://dotnet.microsoft.com/download).

```
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

Výsledný soubor je `publish\SvgView.exe`.

## Technologie
- [Svg.Skia](https://github.com/wieslawsoltes/Svg.Skia) — vykreslování SVG
- [SkiaSharp](https://github.com/mono/SkiaSharp) — 2D grafika
- Windows Forms (.NET 8)

## Licence
MIT — viz [LICENSE](LICENSE).
