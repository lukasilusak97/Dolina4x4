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
| `Assets/Dolina/Skripty/Vozidla` | fyzika auta, motor, prevodovka, katalóg podvozkov, motorov (`Zostava.cs`), náklad (`Naklad.cs`), opotrebenie a kvapaliny (`Servis.cs`), navijak (`Navijak.cs`) a chôdza hráča (`Chodec.cs`); korby sú v `Resources/vozidla/*.json` |
| `Assets/Dolina/Skripty/Siet` | spoločná hra v miestnej sieti bez servera pre 4 hráčov: hľadanie hry cez UDP a spojenie cez TCP na porte 47404 (`Hladanie.cs`, `Relacia.cs`), spoločné koľaje (`KolajeSiete.cs`), vozidlá v doline a kto ich počíta (`Park.cs`, `Stroj.cs`), rampa v garáži (`Rampa.cs`), postavy hráčov (`Clovek.cs`), kúpené veci a peniaze (`Tovary.cs`), autá ostatných (`Duch.cs`, `Spolocna.cs`). Pri zmene správ treba zvýšiť `Relacia.Verzia` |
| `Assets/Dolina/Skripty/Kreslenie` | všetko, čo je vidieť |
| `Assets/Dolina/Skripty/Zvuk` | zvuk podľa motora a okolia; nahrávky sú v `Resources/zvuky`, z webu ich dá `nastroje/prenos/zvuky.mjs` |
| `Assets/Dolina/Skripty/Hra` | spojenie častí: hráč pešo a za volantom (`Hra.Hrac.cs`), výmena častí v garáži (`Hra.Garaz.cs`), obchod a servis (`Hra.Servis.cs`), uloženie, kamera, ovládanie |
| `Modely/*.blend` | zdroj modelov: `vozidla.blend` a `svet.blend`, do hry ich dá `nastroje/blender/vyvoz.py` |
| `nastroje/benzinka.py`, `nastroje/blender/doplnky.py` | jednorazové úpravy, ktoré pridali benzínku do mapy a stierače, majáky, rampy a benzínku do modelov |
| `nastroje/garaz.py`, `nastroje/blender/chodec.py` | jednorazové úpravy: garáž s rampou v mape a v modeli, hrdlá nádrží, pištole a postava hráča |
| `nastroje/obchod.py`, `nastroje/tovar.py`, `nastroje/blender/servis.py` | jednorazové úpravy: obchod na benzínke v mape a v modeli, etikety a modely tovaru, otváracia kapota a nádobky pri motore |
| `nastroje/pristroje.py`, `nastroje/blender/interier.py` | ciferníky a kontrolky palubných dosiek, jednorazová výmena vnútra kabín; ručičky a kontrolky potom riadi `Kreslenie/Pristroje.cs` |

## Skúšky

- `pwsh nastroje/unity.ps1 Dolina.Editor.Skuska.Porovnaj` porovná fyziku s webovou verziou
- `pwsh nastroje/unity.ps1 Dolina.Editor.Skuska.Zatacanie` zmeria polomer zatáčania a náklon všetkých vozidiel, prázdnych aj naložených
- `pwsh nastroje/unity.ps1 Dolina.Editor.Hranie.Spusti -Grafika -Bez -Okno` zahrá hru umelými prstami
- `pwsh nastroje/unity.ps1 Dolina.Editor.Snimky.Odfot -Grafika` odfotí miesta na mape do `Build/snimky`; `-Len naklad` odfotí len snímky, ktorých meno tak začína
- `pwsh nastroje/unity.ps1 Dolina.Editor.SpoluSkuska.Spusti` skúša spoločnú hru bez obrazu: pripojenie, koľaje, náraz, ťahanie, odchod hráčov, poškodené správy
- `pwsh nastroje/spolu.ps1` zostaví hru pre Windows a spustí ju dvakrát proti sebe
- `pwsh nastroje/zvuk.ps1` zmeria, či zo zostavenej hry ide zvuk
- `pwsh nastroje/ovladac.ps1` prejde menu a panely umelým herným ovládačom a odfotí ich
- `pwsh nastroje/kontrola.ps1` zostaví hru pre Windows a odfotí ju na Vulkane
- `pwsh nastroje/unity.ps1 Dolina.Editor.Nahraj.Jazdu` nahrá zvuk jazdy do `Build/zvuk`, `node nastroje/prenos/zvuk_porovnaj.mjs` ho porovná s webom
