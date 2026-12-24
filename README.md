# Dolina 4x4 (Unity, Android)

Natívna verzia webovej hry Dolina 4x4. Pôvodný webový zdroj je na porovnanie v `web/` (opis častí je vo `web/README.md`).

- Unity 6000.5.0f1, URP, fyzika [Box3D](https://github.com/Suvitruf/box3d-unity)
- Miestna kompilácia APK: `pwsh nastroje/zostav.ps1`
- Podpisový kľúč APK nie je v repozitári. Leží na PC v priečinku z premennej `DOLINA_PODPIS`. Bez neho sa nová verzia nedá nainštalovať cez starú, preto si ho zálohuj.
- Vydanie: push do `main` z tohto PC skompiluje APK a dá ho do GitHub Releases (`nastroje/vydaj.ps1`).

## Časti

| Priečinok | Čo tam je |
| --- | --- |
| `Assets/Dolina/Skripty/Svet` | terén, blato a koľaje, voda, mapa, stavby |
| `Assets/Dolina/Skripty/Vozidla` | fyzika auta, motor, prevodovka, katalóg podvozkov, motorov (`Zostava.cs`), náklad (`Naklad.cs`) a navijak (`Navijak.cs`); korby sú v `Resources/vozidla/*.json` |
| `Assets/Dolina/Skripty/Kreslenie` | všetko, čo je vidieť |
| `Assets/Dolina/Skripty/Zvuk` | zvuk podľa motora a okolia; nahrávky sú v `Resources/zvuky`, z webu ich dá `nastroje/prenos/zvuky.mjs` |
| `Assets/Dolina/Skripty/Hra` | spojenie častí, kamera, dotykové ovládanie |
| `Modely/*.blend` | zdroj modelov: `vozidla.blend` a `svet.blend`, do hry ich dá `nastroje/blender/vyvoz.py` |

## Skúšky

- `pwsh nastroje/unity.ps1 Dolina.Editor.Skuska.Porovnaj` porovná fyziku s webovou verziou
- `pwsh nastroje/unity.ps1 Dolina.Editor.Hranie.Spusti -Grafika -Bez -Okno` zahrá hru umelými prstami
- `pwsh nastroje/unity.ps1 Dolina.Editor.Snimky.Odfot -Grafika` odfotí miesta na mape do `Build/snimky`; `-Len naklad` odfotí len snímky, ktorých meno tak začína
- `pwsh nastroje/kontrola.ps1` zostaví hru pre Windows a odfotí ju na Vulkane
- `pwsh nastroje/unity.ps1 Dolina.Editor.Nahraj.Jazdu` nahrá zvuk jazdy do `Build/zvuk`, `node nastroje/prenos/zvuk_porovnaj.mjs` ho porovná s webom
