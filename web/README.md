# Dolina 4x4: mapa 2 x 2 km
- `svet.js` terén: štvorstrom chunkov (CDLOD), sťahovanie dlaždíc, vyjazdené koľaje, `world.ground(x, z)` a `world.surf(x, z, out)` pre fyziku
- `voda.js` hladina, vlnky okolo auta (`Ripples`), špliechanie a blato na aute; `detaily.js` trstina, paprade, kamienky, pne a kmene (s nárazmi), lístie, vtáky
- `priroda.js` stromy a tráva; `stavby.js` budovy, most, priehrada; `obloha.js` obloha, hmla, farby
- `skaly.js` skalné steny (rozmiestnenie v `skaly.json`, vyrobí ho `nastroje/skaly.py`; po novom pečení mapy ho spusti znova), konáre a lístie
- `hra.js` ovládanie, kamera, slučka (najviac 60 snímok za sekundu, premenná `FPS`); fyzika a auto sú opísané nižšie v časti Podvozky
- `nastroje/bake.py <výstup>` vypečie výšky, cesty, stromy a dlaždice (Python: numpy, scipy, numba, Pillow). Rozloženie mapy je hore v súbore. Potom raz spusti `nastroje/cesty_hladke.py` (vyhladí vlny ciest) , `nastroje/krizovatky.py` a `nastroje/skaly.py`.
- Textúry: Poly Haven a CC0 Textures (CC0) cez balík aframe-enviropacks, listy a kôra z ez-tree (MIT, Daniel Greenheck)

Štart `ROVNO` je na Priehradnej ceste, kde je cesta 125 m rovná (do 11 cm).

## Jazda rovno: bez autokorekcie
Pravidlo od Lukasa: auto sa nesmie samo opravovať, vždy treba nájsť príčinu. Volant (`steering` v `auto.js`) robí len to, čo vodič.
- Príčiny, ktoré auto stáčali: ramená šikmé o 0,2 m natáčali nápravy pri náklone rámu, tiahlo riadenia nešlo po rovnakom oblúku ako Panhardova tyč. Opravené v geometrii (`prenes_auto.py`).
- Reakcia kardanu je plná (predtým 12 %), vplyv tiahla na kolesá je plný (predtým 15 %).
- Pomôcky, ktoré ostali: automatická brzda pri státí (`car.hold`), menšie natočenie kolies v rýchlosti (`hra.js`, `step`), obmedzenie pretáčania kolies pri plyne (`max(v, 0) + 4.5`), regulátor otáčok, ktorý drží rýchlosť aj z kopca.

## Blato a voda
- `world.mudDepth` (svet.js) povie hĺbku mäkkej vrstvy, koľaje si pamätá `Ruts`. Mimo cesty v močiari je blato hlbšie ako v koľajach.
- Koleso sa zabára podľa zaťaženia a prešmykovania (`fyzika.js`). Nápravy a rám hrnú blato v `mire()`, vztlak a prúd vody sú v `mire()` a `swim()`. Všetko sú sily v mieste dotyku, žiadne riadenie auta.
- `world.wl` má výšku hladiny a prúd. Vlnky sú len na obraz, na auto nepôsobia.

## Podvozky a výber nákladiaka
- `podvozky.js` (rozmery), `model.js` (model) a jadro fyziky prichádzajú z `../podvozok`. Do mapy ich prevezme `nastroje/zloz.sh [zdroj]`. Zatiaľ sa berú z `../podvozok/next`.
- `fyzika.js` sa skladá z jadra a z `nastroje/fyzika_mapa.js` (terén, koľaje, blato, voda). Neupravuj ju ručne.
- `auto.js` spája model s mapou a má výšku páky riadenia (`PIT`) doladenú pre mapu. Po zmene geometrie ju treba znova zmerať na rovine pri 45 km/h.
- `useCar(id, x, z, yaw)` v `hra.js` postaví podvozok pri prvom výbere, potom ho len prepína. Tlačidlo `Nákladiak` je na obrazovke mapy.
- `nastroje/auto_skuska.js` je jednoduchý model z valcov na skúšanie fyziky. `nastroje/stary_prenes_auto.py` sa už nepoužíva.

## Plná krajina okolo ciest
- `python3 nastroje/uzavri.py [výstup]` vezme pôvodnú krajinu z `nastroje/zaklad/` a prepíše `tiles/`, `trees.webp`, `map.json`, `skaly.json` a `over.webp`. Treba numpy, scipy, numba, Pillow. Spúšťaj ju z miestneho priečinka, napr. `/tmp`.
- Pridá štyri skratky (`kind: 'trail'`), odpočívadlá na otáčanie (`map.json.bays`), násypy pri cestách, les, balvany, skalné bloky a padnuté kmene (druh stromu 6). Potom záplavou hľadá medzery, cez ktoré by prešlo auto, a zaplní ich.
- Voľné zostávajú cesty, areály, Močiar a lúka pri Salaši. Balvan nižší ako asi 1,7 m a padnutý kmeň auto s uzávierkami prelezie, preto sa nerátajú ako prekážka.
- Pri odpočívadlách sa nestavajú stĺpy vedenia (`stavby.js`), lebo sa na nich dlhé auto zaseklo.

## Tvar terénu a mapa vlhkosti
- `nastroje/teren.py` volá `uzavri.py`. Pridá kopčeky, vodnú eróziu (`potoky`, `erode`), zvlnené a naklonené cesty a drobné nerovnosti. Nastavenia pre každú cestu sú v tabuľke `DRUH`: sklon, náklon, vlnky, podiel blata, najvyšší stupeň blata, rozšírenie.
- Vlhkosť počíta `mokro`: kam steká voda, kde ostáva stáť a aký je sklon. Hodnota 0 až 1 je v dlaždiciach v kanáli blata (`surf()[0]`), z nej sa berie sila blata, vzhľad, hĺbka misy aj šírka cesty.
- Ručná úprava vlhkosti: obrázok `nastroje/zaklad/vlhkost_uprava.png` (sivá nemení nič, biela pridá vodu, čierna vysuší), potom znova spustiť `uzavri.py`.
- `vlhkost.webp` je tá istá mapa na prezeranie, v hre tlačidlo Vlhkosť na mape.

## Pohon, blato a navijak
- Radenie je v `prevodovka.js`, ako v SnowRunneri: volič `S.gear` je `R N L H A`, v `L` sú stupne `S.low` -1, 0, 1 (L−, L, L+). Prepína ho len `shift(prevod, prekresli, stupeň)` v `hra.js`, ktorý z voliča, pohonu a uzávierky zloží `S.tc` (`2H`, `4H`, `2L`, `4L`), `S.lf` a `S.lr` pre fyziku a model.
- Čo má ktoré vozidlo, hovorí tabuľka `POHON`: `awd` a `dif` sú `stale`, `volba` alebo `nema`, `low` je zoznam stupňov redukcie. Vylepšenie je rozdiel, `pohon('6x6', { awd: 'stale' })`. Nové vozidlo = jeden riadok. Prepínateľná uzávierka ide len v L a R.
- Pripojený pohon všetkých náprav (`volba`) obmedzí A na 36 km/h, stály pohon rýchlosť neuberá.
- A má dva stupne a zaradí dvojku, len ak ju kopec dovolí utiahnuť (`treba`). H je na rozjazd slabé a nepreraďuje. V N je motor odpojený a auto sa z kopca rozíde. Brzda v A po zastavení cúva, v ostatných len brzdí, cúva sa plynom v R.
- Ťah: základ je v `nastroje/prenes_fyziku.py` (3400 a v redukcii 11000), podiel podľa stupňa dáva `ctrl.f`. Stredný ťah (asi 0,3 až 0,6) cez reakciu kardanu nakloní rám a tyče riadenia natočia kolesá asi o 0,05°, preto sú A2 a H ladené na 0,8. Po zmene ťahu zmeraj vybočenie na rovine.
- `mudDepth` v `svet.js` mení vlhkosť na hĺbku: do .5 plytké, do .75 hlboké, vyššie bahnisko. Odpor a zahrabávanie sú v `touch()` v `nastroje/fyzika_mapa.js`: `1.05 * (z / 2R) ^ .7` je odpor podľa zaborenia, `.035` rýchlosť zahrabávania pri preklze.
- Koľko blata je na ktorej ceste, nastavuje tabuľka `DRUH` v `nastroje/teren.py`.
- Navijak: `car.hook(bod, vpredu)`, `car.cable`. Lano je pružina, ktorá len ťahá, najviac 1,4-násobkom tiaže auta. Kotvu vyberá `hook()` v `hra.js` podľa smeru kamery.

## Kabíny a svetlá
- `kabiny.js` stavia kabíny v metroch od prvej nápravy. Tvar a rozmery sú v `TVAR`, farba a kvádre pre nárazy v `KABINY`, obrys pre ikonu v `OBRYS`. Korba tam nie je, bude samostatná.
- Kvádre `hull` pridáva do fyziky `nastroje/prenes_fyziku.py`. Hmotnosť nepridávajú, tá je v `podvozky.js`.
- `cab.ghost(true)` spraví kabínu priehľadnou, `cab.light({ on, brake, rev, dark })` rozsvieti sklá. Kužeľ svetla na cestu robí `makeLights`.
- Spoje s podvozkom počíta `kabSpec()` v `kabiny.js`: koniec stĺpika volantu a vstup prevodky riadenia (`stlp`), silentbloky kabíny (`uloz`), držiaky pre korbu (`nastavba`), posun motora a prevodovky dopredu (`mot`, len 8x8, do prídavnej prevodovky ide hriadeľ). `model.js` ich berie zo `spec.kab`. Bez neho kreslí samotný podvozok ako predtým.
- Terénne autá majú radiacu páku priamo na prevodovke, nákladiaky ju majú v kabíne a k prevodovke idú lanká. Volant sa točí presne s hriadeľom riadenia. Tieto diely (`B.R`) vidno aj pri priehľadnej kabíne.
- Je to len kreslenie, fyzika sa nezmenila. Predný stabilizátor je s kabínou pod rámom. Kolesá sú overené proti blatníkom pri náklone nápravy 0,29 rad, zdvihu 0,10 a natočení 0,5 rad (skutočný doraz je asi 24°).
- Pre noc nastav `sky.dark` (0 deň, 1 noc). Obloha, hmla a voda majú denné farby priamo v shaderoch, treba ich ešte upraviť.

## PBR textúry nákladiakov
- `laky.webp` skladá `nastroje/laky.py`: 9 materiálov (lak, plast, plát, odliatok, kov, látka, sklo svetla, chladič, ryhovaný plech), pre každý farba, normála a (tienenie, drsnosť, kovovosť). Zdroje sú ambientCG (CC0) z balíka aframe-enviropacks, zvyšok je dopočítaný.
- `laky.js`: `skin(materiál, druh)` nasadí textúry, `boxUV` ich rozbalí na povrch, `dressChassis` oblečie materiály z `model.js`, `decals` kreslí tabuľku, budíky a znak. Samotný `model.js` sa nemení.
- Motor, chladič a potrubia robí `motor()` v `kabiny.js` podľa tabuľky `MOTOR`. Pri priehľadnej kabíne ostávajú vidno.
- Blato na aute je v `makeDirt` vo `voda.js`: tenký povlak, hrubé blato a jeho reliéf.

## Zvuk
- Zdroj a výroba zvukov je v `../zvuky` (README tam). Do hry patria kópie `zvuk.js`, `pohon.js`, `profily.js` a priečinok `zvuky/` (bez `porovnanie-*` a bez motorov, ktoré žiadne vozidlo nemá).
- `ozvuc.js` spája fyziku so zvukom. Zvuk patrí motoru, nie vozidlu: ktorý motor je v ktorom vozidle, hovorí `VOZIDLA` v `profily.js`. Nové vozidlo = jeden riadok.
- Vylepšenia: `__hra.zvuk.vylepsi({ motor, vylepsenia: ['vyfuk-sport', 'turbo-velke'] })`.
- Fyzika údaje pre zvuk len zapisuje (`car.zvuk()`: ťah motora, nárazy, dorazy, pruženie), časť `//# zvuk` v `nastroje/fyzika_mapa.js`. Porovnaním dráh pred zmenou a po nej na 16 jazdách vyšla jazda do posledného čísla rovnaká.
- Tlačidlo reproduktora alebo kláves Z vypne zvuk, voľba sa pamätá (`dolina-zvuk`).
- Motor je na začiatku a po výmene vozidla zhasnutý. Stav drží `motor.js` (0 zhasnutý, 1 štartuje, 2 beží), číta ho hra aj zvuk. Ťah príde až v stave 2, časy `start: { chyti, ide }` podľa nahrávky sú v `MOTORY` v `profily.js`. Štartuje tlačidlo, kláves B alebo nové stlačenie plynu. Brzda a riadenie idú aj bez motora, navijak len ak má vozidlo v `POHON` `navijak: 'samostatny'`. `Pohon` dostane z hry skutočne zaradený stupeň (`stupen`) a neutrál (`volno`), sám radí len bez nich (skúšobná stránka zvuku). Po pustení plynu motor klesne na voľnobeh a nikdy sa sám nevytočí. V redukcii ostáva spojený s kolesami.
- `tah` v `VOZIDLA`: podiel najvyšších otáčok pri najvyššej rýchlosti. Musí padnúť tam, kde má nahrávka pod záťažou dlhý ustálený kus (vozik 2000 až 2500, r6 1650 až 1850), inak zvuk skáče po krátkych kúskoch.
- `okolie.js` hrá všetko okolo motora z hotových nahrávok v `zvuky/podvozok.mp3` (vyrobí ich `../zvuky/nastroje/podvozok.py`): cesta, blato, voda, šmyk, dorazy pruženia, vŕzganie, nárazy (drevo, kameň, kov), navijak a vzduchové brzdy (`brzdy: 'vzduch'`). Pre nové vozidlo netreba nič nastaviť, výška tónu ide podľa jeho mierky `k`.

## Korby a náklad
- `naklad.js` má tabuľky bez three.js: `MATERIALY` (miest 1, 2 alebo 3, hmotnosť, rozmery), `KORBY` podľa vozidla, `SKLADY` (čo je na ktorom mieste mapy) a pravidlá, čo sa kam zmestí (`prekazka`). Nová korba = jeden riadok, nový materiál = riadok v `MATERIALY`, ikona v `IKONY` a model vo `VEC` v `korby.js`.
- Prvá korba v zozname je základná a má vždy 2 miesta (želanie od Lukasa). Klanicová berie len dlhý materiál (`dlhy`), guľatina ide len na ňu (`klanice`).
- Jedno miesto má na nákladiaku 1,25 m. Terénne autá vozia menšie balenie: dĺžka 0,64-násobok, hmotnosť desatina (`TRIEDA`).
- `korby.js` kreslí korby, materiál a sklady. Sklady si miesto hľadajú samy (`makeSklady`): pri ceste, mimo stavieb, stromov a odpočívadiel.
- Fyzika: `car.nalozit(telesa(...))` pridá telesá rámu a prepočíta hmotnosť a ťažisko, časť `//# naklad` v `nastroje/fyzika_mapa.js`. Bez korby je jazda do posledného čísla ako predtým.
- Pruženie pri náklade: vzadu perá, ktorých tuhosť rastie s nákladom (sadne asi o polovicu zdvihu), vpredu predpätie a tuhosť v oboch smeroch. Predok sa nesmie výrazne zdvihnúť ani klesnúť, lebo tiahlo riadenia má iný oblúk ako Panhardova tyč a zmena výšky natočí kolesá. Po zmene hmotnosti alebo korby zmeraj vybočenie na rovine: na 130 m má byť do 1,3 m, ako prázdne auto.
- Vybratá korba sa pamätá (`dolina-korby`), náklad len do obnovenia stránky. Naklopenie nákladu a strata pri prevrátení zatiaľ nie sú.

## Ovládanie na obrazovke
- Pravidlo od Lukasa: počas jazdy sú na tlačidlách len ikony a písmená prevodov, žiadne vyskakovacie nápovedy ani rady. Význam nesie `aria-label`.
- Keď sa niečo nedá, tlačidlo krátko blikne (`nie(id)` v `hra.js`). Pri prevrátení sa ukáže len ikona návratu, tlačidlo Na cestu je aj na mape.
- Ikona pohonu (`osi`) sa kreslí podľa počtu náprav vozidla, plné kolesá sú hnané. Tlačidlá majú najmenej 44 px, pedále 64 × 76.

## Spoločná hra (najviac 4 hráči)
- `siet.js` prenos, `duch.js` auto iného hráča, `coop.js` zoznam hier, kreslenie, mená, laná a značky na mape. Beží na schopnosti `room` artefaktu (deklarácia `{ room: {}, user: { scopes: ['profile'] } }`), vlastný server netreba. Pripojiť sa vie len prihlásený človek, s ktorým je artefakt zdieľaný, cez verejný odkaz to nejde.
- Posiela sa len „prítomnosť“ (jeden objekt na hráča, najviac 4 KiB, asi 16-krát za sekundu), lebo správy (`emit`) by potrebovali vyššie práva. Medzistavy sa môžu stratiť, preto sú v nej vždy úplné údaje.
- Každý počíta fyziku len svojho auta. Cudzie auto sa ukazuje o 0,15 až 0,3 s neskôr, aby šlo plynulo.
- Koľaje: `Ruts.zmeny` zbiera zmenené štvorce 1 × 1 m, `siet.js` ich pošle a drží v objekte, kým ich všetci nepotvrdia. Každý štvorec má verziu, vyššia platí, pri zhode ostane hlbšia stopa. Nováčikovi pošle hostiteľ (obsadené miesto s najnižším číslom) všetky koľaje, najprv tie okolo neho. Kto má telefón v pozadí, dostane zmeny po návrate.
- Dotyk áut (`//# druhi` v `nastroje/fyzika_mapa.js`): pružný nárazník hlboký 0,35 m, v ňom pevné jadro, pri náraze výmena hybnosti. Silu počítajú obaja hráči rovnako, každý na svojom aute.
- Navijak o cudzie auto: pružnejšie (kinetické) lano, inak by sa pri oneskorení rozkmitalo. Koho ťahajú a sám nedáva plyn ani brzdu, má kolesá voľné.
- Cudzie autá majú tri úrovne detailu: do 13 m všetko, do 50 m bez dielov podvozka, ďalej bez tieňa. Motor hrá z nahrávky, ktorá je už v pamäti.
- Skúšky (Node, balík three): `nastroje/siet_skuska.mjs` (koľaje musia byť u všetkých rovnaké), `nastroje/dotyk_skuska.mjs` (nárazy, tlačenie, lano pri oneskorení 0,1 a 0,25 s), `nastroje/duch_skuska.mjs` (plynulosť). Po zmene kabín obnov kvádre v `nastroje/hull.mjs`.
- Zatiaľ sa nesynchronizuje: vlnky na vode, hrudky blata ďalej než 45 m a preloženie nákladu medzi autami.

## Výkon
- `vykon.js`: `Vykon` počas jazdy meria časti slučky (`vyk.m(i)` v `hra.js`, názvy v `CASTI`), zvlášť osamote a v spoločnej hre, a pri záseku nad 50 ms zapíše príčinu. `skuska` skrýva časti scény a meria, koľko sa ušetrí. Obrazovka je Mapa → Výkon.
- Tlačidlo Uložiť pre Clauda zapíše záznam do databázy artefaktu, kolekcia `vykon` (pole `text` a `udaje`). Číta ho len vlastník.
- Kvalita: `STUPNE` v `hra.js` sú dvojice [rozlíšenie, úroveň detailov]. `quality` ide nadol, keď zariadenie nestíha, stupeň sa pamätá (`dolina-kvalita`). Úroveň mení hustotu trávy a lesa, tieň, `ter.detail` a drobné diely vlastného auta (`usetri` v `auto.js`).
- Pevná zem pre fyziku (`groundShape`) sa prepočítava po riadkoch počas 0,35 s. Naraz to robilo zásek každých asi 8 m jazdy.
- Nemeň počas hry `castShadow` na slnku: zmení to všetky shadery. Na skúšku tieňov slúži `shadowMap.autoUpdate`.
- Úroveň 2 (od stupňa 4 v `STUPNE`) je pre slabšie grafiky, ladené podľa záznamov z Adreno 619 a odporúčaní Qualcommu pre mobilné čipy. `lacne.js` zlúči pevné diely auta do jednej zjednodušenej siete kreslenej naraz (pri priehľadnej kabíne sa kreslia pôvodné diely). Pružiny majú menej bodov (`spec.hrube` v `model.js`, platí od ďalšieho načítania).
- `povrch.js`: na úrovni 2 sa povrch terénu nepočíta v každej snímke. Zloží sa do štyroch textúr okolo kamery (`UROVNE`) a dokresľuje sa len nový pás pri pohybe a políčka 2 × 2 m so zmenenou stopou (`Ruts.oznac`). Plný aj skladaný povrch používajú ten istý kód `SUR` vo `svet.js`; čo platí len pre jeden z nich, je za `ZLOZ`. Kontrola: obraz po jazde sa musí zhodovať s obrazom po `ter.klip.zrus()`.
- Materiály s `LACNE` majú tieň zo 4 čítaní (`obloha.js`), s `HMLA_V` hmlu a mraky vo vrcholoch. `nature.lacne` skráti vzdialenosti detailov na `BLIZ`, vymení materiály za jednoduchšie a listy kreslí až po teréne, lebo `discard` a `alphaTest` vypínajú na mobilnom čipe skoré vynechanie zakrytých bodov.
- Kto na stupni `PLYN` nestíha 60 snímok, dostane rovnomerných 30. Pod `PLYN` sa znižuje ostrosť, len keď nestíha ani 30 a keď to preukázateľne pomáha. Keď 30 drží, ostrosť sa skúša zvýšiť.
- Pri 30 snímkach sa ostrosť riadi aj podielom vypadnutých snímok (`vypad`), nielen priemerom. Že zariadenie patrí na 30, sa pamätá (`dolina-snimky`).
- `box3d.js` má vypnuté hodiny (`_emscripten_get_now`, `_clock_time_get` vracajú 0). Knižnica nimi len meria sama seba a volania do JS brali asi desatinu fyziky. Pri výmene knižnice to urob znova.
- Tieň lacného auta kreslí hrubší tvar (`tvarTiena` v `lacne.js`) z toho istého zásobníka. Obrázky stromov sú orezané podľa tvaru (`orez` v `priroda.js`).
- Vzdialený les má na slabších zariadeniach vlastný shader (`lesRychly` v `priroda.js`) so svetlom vo vrcholoch. Smer slnka berie z `map.sun`, lebo `sky.sun` ešte pri tvorbe nemá polohu. S reflektormi sa prepne na plné osvetlenie (`nature.svetla`).
- Nový pás povrchu sa kreslí po kúskoch počas viacerých snímok (`pas` v `povrch.js`, strop `ROZPOCET`). Zmenšeniny sa robia až po dokončení pásu.
- `cipMs` v `hra.js` je odhad času čipu cez `fenceSync`. Keď je pod 15 ms a snímky nevypadávajú, hra skúsi 60.
- Do grafiky posielaj v snímke čo najmenej. Koľaje idú po zmenených štvorcoch (`Ruts.posli`), zmenšeniny povrchu najviac pre jednu úroveň za snímku (`Klip.zmensi`), trávu, papradie a lístie drží `Miesta` v `detaily.js` nahusto bez prázdnych kusov.
- Les a skaly majú na úrovni 2 väčšie dávky (`hrube` v `priroda.js`). Lacné auto obsahuje aj korbu a náklad, po preložení sa zloží nanovo. Pružiny stáča grafika; vzorec v `lacne.js` musí sedieť s `coil` v `model.js`.
- Záznam obsahuje aj čas grafického čipu (`EXT_disjoint_timer_query_webgl2`, ak ho prehliadač dovolí), rozdelenie dĺžky snímok a `UDALOSTI`: ak je udalosť pri zásekoch oveľa častejšia než v bežných snímkach, je podozrivá.
- `zjednodus.js` je meshopt_simplifier z balíka meshoptimizer 1.3.0 (MIT).
