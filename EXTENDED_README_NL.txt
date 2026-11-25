CLAUDE USAGE WIDGET VOOR WINDOWS - UITGEBREIDE HANDLEIDING
==========================================================
Dit is de uitgebreide handleiding: achtergrond, alle meldingen en wat je
doet als er iets misgaat. Een korte handleiding met afbeeldingen staat
in Claude_Usage_Widget_Handleiding.docx. (English: Claude_Usage_Widget_
Guide.docx, and EXTENDED_README.txt for this extended guide.) De scripts
en de widget zelf tonen hun meldingen in het Engels; die staan hieronder
letterlijk, met uitleg in het Nederlands.

Deze widget toont op de taakbalk hoeveel je van je Claude-limieten hebt
gebruikt: de sessielimiet van 5 uur, de weeklimiet en, bij abonnementen
die er een hebben, de aparte weeklimiet voor Fable. Klik erop voor een
paneel met balken en resettijden.

Hij staat er altijd:
  - Hij start met Windows en blijft aan, ook als je Claude niet
    gebruikt. De limieten horen bij je account, niet bij één gesprek:
    elke Claude Code-sessie, chat en app op elk apparaat telt mee voor
    dezelfde 5-uurs- en weeklimiet.
  - Heb je hem afgesloten (menu "Exit"), dan start hij weer bij je
    volgende Claude Code-sessie.
  - Wil je hem liever alleen als je Claude gebruikt? Zet dan in zijn
    menu "Only while Claude runs" aan, of zet "Start with Windows" uit.

De widget gebruikt het Claude-account dat op dit apparaat in Claude Code
is ingelogd. Je kunt er accounts bij zetten en daartussen wisselen met de
pijltjes in het paneel (zie "Meerdere accounts"). Zijn instellingen staan
in zijn menu (rechtermuisknop op de widget, of het tandwiel in zijn
paneel).


SNEL AAN DE SLAG
----------------
Gebruik je Claude Code al (in een terminal of in VS Code) met een betaald
Claude-abonnement:
  1. Deblokkeer de zip en pak hem uit (stap 1 hieronder).
  2. Open de uitgepakte map in Verkenner en dubbelklik op install.cmd.
     Een zwart venster laat zien wat er gebeurt. Staat er "Installation
     finished" (installatie klaar), druk dan op een toets om het te
     sluiten.
  3. De widget staat nu op de taakbalk, naast de pictogrammen bij de
     klok, en start voortaan met Windows.
De stappen hieronder leggen elk onderdeel uit; de Word-handleiding
leidt je er met afbeeldingen doorheen. Gaat er iets mis, kijk dan bij
"Als het niet werkt" verderop.


INHOUD VAN DE ZIP
-----------------
  Claude_Usage_Widget_Guide.docx
                          Korte handleiding met afbeeldingen (Engels).
  Claude_Usage_Widget_Handleiding.docx
                          Korte handleiding met afbeeldingen
                          (Nederlands).
  EXTENDED_README.txt     Deze uitgebreide handleiding in het Engels.
  EXTENDED_README_NL.txt  Dit bestand: de uitgebreide handleiding
                          (Nederlands).
  ClaudeUsage.cs          De broncode van de widget (C#).
  build.ps1               Maakt van de broncode het widgetprogramma
                          (ClaudeUsage.exe), met de C#-compiler die al in
                          Windows zit. Er wordt niets gedownload.
  install.cmd             Dubbelklik hierop om de widget te installeren.
                          Het start install.ps1 voor je (zie stap 4).
  install.ps1             Bouwt en installeert de widget en koppelt hem
                          aan Claude Code.
  uninstall.cmd           Dubbelklik hierop om de widget weer te
                          verwijderen. Het start uninstall.ps1 voor je.
  uninstall.ps1           Haalt alles weer weg.
  LICENSE                 De licentie (MIT): wat je met de widget mag
                          doen.

Er zit bewust geen kant-en-klaar programma in de zip: install.ps1 bouwt
het op je eigen computer uit de broncode, die iedereen kan lezen.

De zip heet ClaudeUsageWidget-v<versie>.zip, bijvoorbeeld
ClaudeUsageWidget-v1.0.0.zip: het getal is de versie van de widget. Welke
versie je hebt geïnstalleerd, staat onderaan het menu van de widget.


WAT JE NODIG HEBT
-----------------
1. Windows 11, of Windows 10 versie 1903 of nieuwer.
   (De widget heeft .NET Framework 4.8 nodig; dat zit daar standaard in.)

2. Een betaald Claude-abonnement. Getest met Pro. Max zou ook moeten
   werken. Ultra, Team en Enterprise zijn niet getest. Een API-key- of
   Console-account heeft geen 5-uurs- of weeklimiet, dus dan is er niets
   te tonen.

3. Claude Code, ingelogd met dat abonnement: de terminalversie (het
   opdrachtregelprogramma "claude") of de Claude Code-extensie voor
   VS Code. Beide bewaren de login in hetzelfde bestand op je computer,
   en de widget leest hem daar. Alleen de Claude desktop-app is niet
   getest.


STAP 1: ZIP DEBLOKKEREN EN UITPAKKEN
------------------------------------
Waar: Verkenner.

1. Klik met rechts op de zip en kies "Eigenschappen".
2. Staat onderaan "Blokkering opheffen" (in een Engelse Windows:
   "Unblock")? Vink dat aan en klik "OK".
   Waarom: Windows markeert gedownloade bestanden. Zonder deze stap kan
   Windows bij het dubbelklikken op install.cmd vragen "Wilt u dit
   bestand uitvoeren?" (kies "Uitvoeren"), of "Windows heeft uw pc
   beschermd" tonen (kies "Meer informatie" en dan "Toch uitvoeren").
3. Klik met rechts op de zip, kies "Alles uitpakken" en pak uit naar een
   map naar keuze, bijvoorbeeld je map Downloads. Het maakt niet uit
   waar: het installatiescript zet de widget zelf op een vaste plek (zie
   "Waar staat wat" hieronder).


STAP 2: CLAUDE CODE (ALS DAT ER NOG NIET IS)
--------------------------------------------
Gebruik je Claude in VS Code en ben je daar ingelogd? Sla dan stap 2 en
3 over: de widget gebruikt de claude.exe die bij de VS Code-extensie
hoort.

Anders heb je de terminalversie nodig. Waar: PowerShell (Start-menu,
typ "PowerShell"). Controleer eerst of hij er al is:

    claude --version

Zie je een versienummer, ga dan naar stap 3. Zie je "not recognized",
installeer hem dan met de officiële installer van Anthropic:

    irm https://claude.ai/install.ps1 | iex

Sluit PowerShell daarna, open een nieuw venster en controleer opnieuw met
"claude --version". Bron: https://code.claude.com/docs/en/setup

Nog steeds "not recognized"? Dan kent Windows de map waarin claude.exe
is geïnstalleerd nog niet (die lijst met mappen heet PATH). Volg "Fix
your PATH" op https://code.claude.com/docs/en/troubleshoot-install

Claude Code met npm geïnstalleerd (npm install -g ...)? Dan is er geen
claude.exe, alleen "claude.cmd". De widget toont dan wel je gebruik,
maar kan je login niet zelf vernieuwen (zie "Automatisch vernieuwen van
de login"). Installeer de versie hierboven, of gebruik Claude in
VS Code.

Mag je op dit apparaat geen software installeren (bijvoorbeeld een
werklaptop), vraag dan eerst je IT-afdeling.


STAP 3: INLOGGEN
----------------
Waar: PowerShell. (Wie in VS Code is ingelogd, kan deze stap overslaan.)

    claude auth login

Er opent een browservenster. Log in met het Claude-account waarvan je het
gebruik wilt zien. Controleer daarna:

    claude auth status

Je hoort "loggedIn": true te zien, met je abonnement bij
"subscriptionType".


STAP 4: INSTALLEREN
-------------------
1. Open de map uit stap 1 in Verkenner (de map waarin install.cmd
   staat).
2. Dubbelklik op install.cmd. Windows verbergt het laatste stuk van
   bestandsnamen, dus je ziet twee bestanden die "install" heten: neem
   het bestand van het type "Windows-opdrachtscript" (Engelse Windows:
   "Windows Command Script"). Het andere opent alleen in Kladblok. Er
   opent een zwart venster dat laat zien wat er gebeurt. Staat er
   "Installation finished" (installatie klaar), druk dan op een toets
   om het te sluiten.

Waarom een .cmd-bestand: dubbelklikken op een PowerShell-script (.ps1)
opent het alleen in Kladblok. install.cmd start install.ps1 met de
optie "-ExecutionPolicy Bypass": standaard voert Windows geen
PowerShell-scripts uit, en deze optie staat dat alleen voor deze ene
keer toe. Er verandert geen instelling. Op een werklaptop kan het zijn
dat dit niet mag; vraag dat dan na bij je IT-afdeling.

Je kunt hetzelfde ook met de hand doen: klik bovenin op de adresbalk van
de map, typ powershell, druk op Enter en voer in het PowerShell-venster
uit:

    powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1

Wat het script doet:
  1. Het bouwt ClaudeUsage.exe uit de broncode (build.ps1).
  2. Het zet de widget in:
         %LOCALAPPDATA%\ClaudeUsageWidget\ClaudeUsage.exe
  3. Het voegt aan je Claude Code-instellingen
         %USERPROFILE%\.claude\settings.json
     een "SessionStart-hook" toe. Dat is een regel die Claude Code
     vertelt: start bij elke nieuwe sessie ook de widget (als die nog
     niet draait). Eerst maakt het
     script een reservekopie (settings.json.bak-datum-tijd). Staat de
     hook er al, dan verandert het niets.
  4. Het zet een verwijderbestand naast de widget:
         %LOCALAPPDATA%\ClaudeUsageWidget\Uninstall Claude Usage Widget.cmd
     Dubbelklik daarop als je de widget wilt verwijderen, ook als je de
     gedownloade map al hebt weggegooid.
  5. Het laat de widget met Windows starten (een instelling voor alleen
     jouw gebruiker; er zijn geen beheerdersrechten voor nodig) en start
     hem meteen.
  6. Het meldt welke Claude Code het vond, bijvoorbeeld
     "Claude Code found: the Claude Code extension for VS Code".

Verwachte laatste regel: "Done. The widget is on the taskbar and starts
with Windows from now on." (Klaar: de widget staat op de taakbalk en
start voortaan met Windows.)

Gele regels die beginnen met "WARNING" betekenen: de widget is
geïnstalleerd, maar er moet nog iets gebeuren. Het script hoef je daarna
niet opnieuw te draaien. De mogelijke waarschuwingen:
  "Claude Code was not found. ..."
      Doe stap 2.
  "Claude Code was found as ..., but not as claude.exe. ..."
      Claude Code is met npm geïnstalleerd; zie het einde van stap 2.
  "Claude Code is not logged in on this computer yet. ..."
      Doe stap 3, of log in bij Claude in VS Code.

Rode tekst betekent dat het script is gestopt. Je settings.json is dan
niet gewijzigd. Zie "Als het niet werkt".


STAP 5: GEBRUIKEN
-----------------
De widget staat op de taakbalk, links van de pictogrammen bij de klok:
"* 14% . W 26%" (sessie van 5 uur en week). Bij abonnementen met een
aparte weeklimiet voor Fable toont hij die ook: "* 14% . W 26% . F 11%".

  - Linkermuisknop: paneel met een balk per limiet, de resettijden, een
    verversknop en een tandwielknop (opties). Sluiten met Esc of door
    ernaast te klikken. Loopt er geen 5-uursvenster, dan staat er
    "Starts with your next message": het 5-uursvenster begint bij je
    eerste bericht. Zonder aparte Fable-limiet staat er "Fable: no
    separate weekly limit on this plan" (geen aparte weeklimiet voor
    Fable bij dit abonnement).
  - Rechtermuisknop op de widget, of het tandwiel in het paneel: het
    menu.
      Refresh now                Nu de cijfers ophalen.
      Accounts >                 Zie "Meerdere accounts" hieronder.
      Start with Windows         Staat aan na het installeren.
      Only while Claude runs     Staat standaard uit. Aan: de widget
                                 sluit zichzelf af (binnen ongeveer 20
                                 seconden) als de Claude-app, Claude Code
                                 en VS Code allemaal dicht zijn.
      Always compact             Staat standaard uit. Aan: altijd het
                                 kleine vierkantje (zie "Volle taakbalk"
                                 hieronder), ook op een eigen plek.
      Position >                 Zie "Positie" hieronder.
      Login renewal >            Zie "Automatisch vernieuwen van de
                                 login".
      Claude Usage Widget x.y.z  Grijs: de versie van de widget.
      Exit                       De widget sluiten tot de volgende start
                                 van Windows of Claude Code-sessie.
  - Positie: standaard staat de widget direct links van het "^"-pijltje
    (verborgen pictogrammen weergeven) en schuift hij mee met het
    systeemvak (de pictogrammen naast de klok) als er pictogrammen bij
    komen of verdwijnen, zodat hij het pijltje nooit bedekt. Je kunt hem
    overal neerslepen; dat geldt alleen voor nu. Wil je een plek
    bewaren, gebruik dan in het menu Position >
      Next to the clock (default)  Terug naar de standaardplek.
      Saved position               Naar je opgeslagen plek (grijs
                                   zolang er nog geen is opgeslagen).
      Save current position        Deze plek wordt de opgeslagen plek.
    Wat je hier kiest, is waar de widget na een herstart verschijnt.
    Sleep je hem terug naast het pijltje, dan schuift hij voor nu weer
    mee met het systeemvak. Groeit het systeemvak later onder de widget,
    dan schuift hij opzij.
  - De balk kleurt oranje vanaf 75% en rood vanaf 90%.
  - Volle taakbalk: laten de taakbalkknoppen te weinig ruimte over naast
    het systeemvak, dan wordt de widget een klein vierkantje, ongeveer zo
    groot als een taakbalkknop: het Claude-sterretje met om zich heen een
    ring per limiet, gevuld zo ver als die limiet gebruikt is. Buiten zit
    de sessie van 5 uur, dan de week, en daarbinnen Fable (als je
    abonnement een aparte Fable-limiet heeft). De ringen hebben dezelfde
    kleuren als de balken. Houd de muis op het vierkantje om de
    percentages te zien, of klik erop voor het paneel. Is er weer genoeg
    ruimte, dan wordt de widget weer normaal. Dit gebeurt alleen naast de
    klok, niet op een zelf opgeslagen plek. Wil je het vierkantje altijd?
    Vink dan "Always compact" aan in het menu.
  - De ster wordt grijs als de laatste update is mislukt. Open het
    paneel om te zien waarom. De percentages tonen dan nog de laatste
    gegevens die wel binnenkwamen (zie "Showing data from" onder
    "Meldingen onderaan het paneel").
  - Volledig scherm: zolang een programma op volledig scherm draait
    (een video, een presentatie, een spel), verdwijnt de widget, net als
    de taakbalk, en daarna komt hij terug.
  - De widget hoort bij de taakbalk (Windows ziet de taakbalk als zijn
    eigenaar), dus de taakbalk kan hem niet bedekken, ook niet als het
    Startmenu of Zoeken openstaat: Windows tilt de taakbalk dan boven het
    Startmenu uit en neemt de widget mee. Herstart Windows de taakbalk
    (bijvoorbeeld nadat Verkenner vastliep), dan blijft de widget open,
    koppelt hij zich aan de nieuwe taakbalk en staat hij binnen een paar
    seconden weer naast het systeemvak (gemeten met een eerdere versie:
    4 seconden, terwijl het systeemvak zich opnieuw opbouwde).
  - De widget ververst elke 5 minuten, en ook ongeveer 30 seconden nadat
    een limiet is gereset. Na "No connection" probeert hij het na
    1 minuut opnieuw. Deze controle is geen bericht aan Claude en kost
    dus niets van je limieten.
  - Hij belast de computer weinig: ongeveer 0,3% van één processorkern
    en ongeveer 40 MB eigen geheugen (gemeten over één minuut terwijl hij
    niets te doen had, op een laptop met 24 logische processors).


MEERDERE ACCOUNTS
-----------------
Gebruik je meer dan één Claude-account, bijvoorbeeld een voor je werk en
een eigen account? De widget kan ze allemaal tonen, één tegelijk.

  - Het hoofdaccount is het account waarmee Claude Code op deze computer
    is ingelogd (stap 3). De widget noemt het "Main".
  - Een account toevoegen: klik met de rechtermuisknop op de widget (of
    op het tandwiel in het paneel), kies Accounts > Add account... en typ
    een korte naam, bijvoorbeeld C2 of Werk. Er opent een zwart venster
    met de eigen login van Claude Code ("claude auth login"), die je
    browser opent. Log daar in met het andere account. Is de browser op
    claude.ai nog ingelogd met je hoofdaccount? Wissel daar dan eerst van
    account. Zodra de login klaar is, toont de widget het nieuwe account.
  - Wisselen: klik op de pijltjes < > bovenin het paneel, druk op de
    pijltjestoets links of rechts terwijl het paneel open is, of kies het
    account onder Accounts in het menu. De widget onthoudt welk account
    hij toonde, ook na een herstart.
  - Met meer dan één account staat de naam van het account op de
    taakbalk: "C2 * 14% . W 26%". Het paneel toont de naam en het
    e-mailadres. Met één account toont het paneel alleen het e-mailadres,
    zodat je ziet welke login de widget gebruikt.
  - Accounts > Rename... verandert de naam die de widget toont (ook voor
    Main). Accounts > Log in again... start de login voor het getoonde
    account, bijvoorbeeld als die login is afgelopen. Accounts >
    Remove... haalt een extra account uit de widget (niet voor Main).
  - Hoe het werkt: elk extra account krijgt een eigen
    Claude Code-instellingenmap:
        %LOCALAPPDATA%\ClaudeUsageWidget\accounts\<naam>
    Claude Code bewaart de login van dat account daar. De documentatie
    van Claude Code beschrijft dit als de manier om meerdere accounts te
    gebruiken: een instellingenmap per account, gekozen met de
    omgevingsvariabele CLAUDE_CONFIG_DIR
    (https://code.claude.com/docs/en/authentication). De widget kopieert
    nooit een login van de ene map naar de andere. Je gewone Claude Code
    blijft het hoofdaccount gebruiken.
  - De widget haalt alleen het gebruik op van het account dat hij toont.
    Een ander account wordt opgehaald zodra je ernaar wisselt. De login
    daarvan wordt op dezelfde manier vernieuwd als die van het
    hoofdaccount (zie "Automatisch vernieuwen van de login"), maar alleen
    zolang dat account getoond wordt.
  - Een login loopt na een tijd af; gebruik verlengt hem niet (volgens
    de documentatie van Claude Code). Het paneel meldt dat dan. Kies dan
    voor dat account "Log in again..." onder Accounts.
  - Een account verwijderen wist zijn map, met de login, alleen op deze
    computer. Het account zelf, en de logins ervan op andere computers,
    blijven zoals ze zijn.
  - De Claude-desktopapp heeft een eigen login, die de widget niet leest.
    In- of uitloggen in de desktopapp verandert dus niets aan wat de
    widget toont. In- of uitloggen in PowerShell ("claude auth login",
    "claude auth logout") verandert het hoofdaccount; de widget volgt
    binnen ongeveer 5 seconden.


ALS HET NIET WERKT
------------------
De widget staat niet op de taakbalk:
  1. Staat er een programma op volledig scherm (een video, een
     presentatie, een venster van Extern bureaublad)? Dan verbergt de
     widget zich bewust, net als de taakbalk.
  2. Start hem met de hand: druk op Windows-toets + R, plak
         %LOCALAPPDATA%\ClaudeUsageWidget\ClaudeUsage.exe
     en druk op Enter.
  3. Verschijnt hij nu wel, maar niet na het opstarten van Windows? Klik
     er met rechts op en kijk of "Start with Windows" is aangevinkt.
     Kijk ook in Taakbeheer > Opstart-apps: "ClaudeUsage" hoort op
     "Ingeschakeld" te staan.
  4. Komt hij na "Exit" niet terug bij een nieuwe Claude Code-sessie?
     Dubbelklik opnieuw op install.cmd (stap 4). Typ in Claude Code
     /hooks om te zien of de hook onder "SessionStart" staat.
  5. Blokkeert Windows hem ("Windows heeft uw pc beschermd", of een
     melding van je virusscanner)? Vraag het dan na bij je IT-afdeling.

De widget toont een melding in plaats van percentages: zie "Meldingen
onderaan het paneel" hieronder.

Kom je er niet uit? Stuur degene van wie je de widget kreeg een
schermafbeelding van het paneel (klik met links op de widget), de versie
(onderaan het menu) en het bestand
    %LOCALAPPDATA%\ClaudeUsageWidget\renew.log
Dat bestand bevat nooit je inlogtoken.


WAAR STAAT WAT
--------------
De widget werkt in elke map en elk project waarin je Claude Code
gebruikt. De hook staat in je persoonlijke Claude Code-instellingen, die
gelden voor alle sessies op deze computer, en niet in een projectmap.

  Wat                      Waar                                     Opmerking
  -----------------------  ---------------------------------------  ------------------------------
  Gedownloade zip en       Maakt niet uit (bijvoorbeeld Downloads)  Na installeren niet meer nodig.
  uitgepakte map
  Het widgetprogramma      %LOCALAPPDATA%\ClaudeUsageWidget\        NIET verplaatsen of
                           ClaudeUsage.exe                          verwijderen: de hook verwijst
                                                                    naar dit bestand.
  Het verwijderbestand     %LOCALAPPDATA%\ClaudeUsageWidget\        Dubbelklik om de widget te
                           Uninstall Claude Usage Widget.cmd        verwijderen (met uninstall.ps1).
  Logboek van vernieuwen   %LOCALAPPDATA%\ClaudeUsageWidget\
                           renew.log
  Extra accounts           %LOCALAPPDATA%\ClaudeUsageWidget\        Een map per account, met de
                           accounts\<naam>                          login. Weg bij verwijderen.
  De hook                 %USERPROFILE%\.claude\settings.json      Geldt voor elke map.
  Positie en instellingen  Register (de instellingendatabase van    Opgeslagen positie,
                           Windows): HKEY_CURRENT_USER\             vernieuwmodel, getoond
                           Software\ClaudeUsageWidget               account, accountnamen en de
                                                                    opties van het menu.
  Start met Windows        Register: HKEY_CURRENT_USER\Software\    Uitzetten in het menu of in
                           Microsoft\Windows\CurrentVersion\Run     Taakbeheer > Opstart-apps.

%LOCALAPPDATA% is meestal C:\Users\<jouw naam>\AppData\Local en
%USERPROFILE% is C:\Users\<jouw naam>. Een map openen: typ het pad,
bijvoorbeeld %LOCALAPPDATA%\ClaudeUsageWidget, in de adresbalk van
Verkenner en druk op Enter.

Uitzonderingen waarin een Claude Code-sessie de widget niet start (dat
telt alleen na "Exit"; normaal start hij met Windows):
  - Een project dat in zijn eigen instellingen alle hooks uitzet
    ("disableAllHooks" in .claude\settings.json van dat project).
  - Een werkcomputer waarop IT alleen hooks uit beheerde instellingen
    toestaat.
  - Gebruik je de omgevingsvariabele CLAUDE_CONFIG_DIR, dan gebruikt
    Claude Code een andere instellingenmap. install.ps1 gebruikt de map
    die is ingesteld op het moment dat het script draait.


AUTOMATISCH VERNIEUWEN VAN DE LOGIN
-----------------------------------
Claude Code blijft ingelogd met een inlogtoken: een sleutel die maar kort
geldig is (bij de test 8 uur). Claude Code vernieuwt hem zelf zodra je
het gebruikt. Verloopt het token terwijl je Claude niet gebruikt, dan
laat de widget het vernieuwen:

  - De widget start onzichtbaar claude.exe met een minimaal bericht
    ("Reply with the single word ok."), standaard met model Claude
    Haiku 5.5 op effort "low" (zo weinig mogelijk nadenken), zonder
    tools, plugins of hooks. Claude Code vernieuwt daarbij zelf zijn
    token.
  - Het model kun je in het menu wijzigen, Login renewal >
      Claude Haiku 5.5 (default)
      Newest Haiku (follows new versions)   De alias "haiku" van Claude
                                            Code, die altijd naar de
                                            nieuwste Haiku wijst.
      Other model...                        Typ een modelnaam,
                                            bijvoorbeeld van een later
                                            goedkoper model. Alleen
                                            letters, cijfers en
                                            . - _ [ ] zijn toegestaan.
    Vernieuwt een gekozen model de login niet (bijvoorbeeld door een
    typefout in de naam), dan probeert de widget het op hetzelfde moment
    nog één keer met Claude Haiku 5.5. In renew.log staat dan "Retrying
    with claude-haiku-5-5".
  - Hij gebruikt de terminalversie van claude.exe als die er is, en
    anders de claude.exe die bij de Claude Code-extensie voor VS Code
    hoort (de nieuwste geïnstalleerde versie).
  - Dat kost een heel klein beetje van je gebruikslimiet. Bij de test
    was het ongeveer 945 tokens (stukjes tekst) per keer, in 3 tot 4
    seconden. Het gebeurt alleen als het token is verlopen (dus ongeveer
    eens per 8 uur) of de server het weigert, en hooguit eens per 30
    minuten. Omdat de widget nu de hele dag draait, gebeurt dit ook op
    dagen dat je Claude niet gebruikt: hooguit ongeveer 3 keer per dag,
    dus ongeveer 2.800 tokens per dag.
  - Dit werkt ook als je 5-uurs- of weeklimiet vol is. Claude Code
    vernieuwt de login voordat het het bericht verstuurt; dat het bericht
    zelf daarna wordt geweigerd, maakt dus niet uit. In renew.log staan
    dan twee regels: "FAILED ...: You've hit your 5-hour limit" en
    "OK ...: login renewed, although the request itself was refused".
    (Nagekeken in de programmacode van Claude Code 2.1.326 en getest met
    een nagebootste claude.exe; nog niet gezien bij een echt volle
    limiet.)
  - Na een geslaagde vernieuwing staat onderaan het paneel
    "login renewed hh:mm".
  - Elke poging wordt vastgelegd (zonder token) in:
        %LOCALAPPDATA%\ClaudeUsageWidget\renew.log
  - Uitzetten: rechtermuisknop op de widget (of het tandwiel in het
    paneel), kies Login renewal en haal het vinkje weg bij "Auto-renew
    login".


MELDINGEN ONDERAAN HET PANEEL
-----------------------------
Bij een extra account (zie "Meerdere accounts") staat in de meldingen
"choose Accounts > Log in again" waar bij het hoofdaccount "run 'claude
auth login'" staat. Doe dat dan in plaats van stap 3.

"... Showing data from hh:mm."
    Komt achter elk van de meldingen hieronder als een update mislukte
    maar een eerdere wel lukte: de balken en percentages zijn van hh:mm,
    niet van nu. Zolang dat zo is, is de ster op de taakbalk grijs.

"Login expired: run 'claude auth login'"
    Het token is verlopen en automatisch vernieuwen staat uit. Zet het
    aan via het menu, of log opnieuw in (stap 3) en klik in het paneel op
    de verversknop. Dezelfde melding verschijnt als de server de toegang
    helemaal weigert (HTTP 403); dan helpt alleen opnieuw inloggen.

"Login expired, auto-renew failed (...)"
    Automatisch vernieuwen is mislukt; tussen de haakjes staat waarom.
      "OAuth token revoked": je login is ingetrokken; log opnieuw in
      (stap 3).
      "claude.exe not found": doe stap 2, of installeer de Claude
      Code-extensie in VS Code.
      "You've hit your 5-hour limit" (of weekly limit): de login kon niet
      worden vernieuwd terwijl je limiet vol is. Met Claude Code 2.1.326
      hoort dat niet te gebeuren (zie "Automatisch vernieuwen van de
      login"), maar andere versies kunnen anders werken. Zodra de limiet
      is gereset, lukt het vernieuwen.
      "next try hh:mm": de vorige poging was minder dan 30 minuten
      geleden; de widget probeert het op dat tijdstip opnieuw.

"Login expired, auto-renew did not refresh it: ..."
    claude.exe draaide zonder fout, maar het token bleef hetzelfde. Log
    opnieuw in (stap 3).

"Login rejected ..."
    De server weigerde een token dat nog niet verlopen was (bijvoorbeeld
    nadat je op een andere computer opnieuw hebt ingelogd). De widget
    laat Claude Code het dan één keer vernieuwen, zoals hierboven. Helpt
    dat niet, log dan opnieuw in (stap 3).

"Not logged in: run 'claude auth login'"
    Op dit apparaat is Claude Code nog niet ingelogd. Doe stap 3.

"Not logged in: choose Accounts > Log in again"
    Een extra account zonder login. Kies Accounts > Log in again... in
    het menu terwijl dat account getoond wordt.

"Log in in the window that opened. ..."
    Je hebt een account toegevoegd of Log in again gekozen, en de login is
    nog niet klaar. Maak hem af in het zwarte venster en de browser. Dat
    venster per ongeluk gesloten? Kies dan nog een keer "Log in again..."
    onder Accounts.

"Cannot read the Claude Code login file"
    Het bestand %USERPROFILE%\.claude\.credentials.json is beschadigd, of
    Claude Code hield het langer dan ongeveer een seconde vast. De widget
    probeert het bij de volgende verversing opnieuw. Blijft de melding
    staan, log dan opnieuw in (stap 3).

"Rate limited (HTTP 429) ..."
    De server weigert tijdelijk omdat er te veel verzoeken waren. De
    widget wacht dan zelf langer (10, 20, 40, daarna 60 minuten) en meldt
    wanneer hij het opnieuw probeert. Tot dan doet de verversknop niets;
    vaker klikken zou het alleen erger maken.

"No connection"
    Geen internet, of een proxy (een tussenserver die sommige bedrijven
    gebruiken) of firewall blokkeert api.anthropic.com. De widget
    probeert het na 1 minuut opnieuw (bijvoorbeeld nadat de computer uit
    de slaapstand komt).

"HTTP" gevolgd door een getal
    De server gaf een antwoord dat de widget niet verwacht. Hij probeert
    het bij de volgende verversing opnieuw (na 5 minuten). Blijft het,
    zie "Als het niet werkt".

"Unexpected response format"
    Anthropic heeft het antwoord van de server veranderd. De widget moet
    dan worden aangepast.

"Unexpected error"
    Er ging iets mis in de widget zelf. Hij probeert het bij de volgende
    verversing opnieuw. Blijft het, zie "Als het niet werkt".


WAT DE WIDGET MET JE GEGEVENS DOET
----------------------------------
  - Hij leest het inlogtoken uit:
        %USERPROFILE%\.claude\.credentials.json
    (bij een extra account: .credentials.json in zijn map onder
    %LOCALAPPDATA%\ClaudeUsageWidget\accounts) en stuurt dat alleen naar
    api.anthropic.com, om je gebruik op te vragen. Het token wordt niet
    opgeslagen, gelogd of gewijzigd.
  - Hij leest het e-mailadres van elk account uit het eigen bestand
    .claude.json van Claude Code, om het in het paneel en het menu te
    tonen. Hij stuurt het nergens heen.
  - Dat token geeft volledige toegang tot je Claude-account (bij een
    Team- of Enterprise-abonnement: tot het account van je organisatie).
    Installeer de widget dus alleen uit een bron die je vertrouwt.
    install.ps1 bouwt het programma op je computer uit ClaudeUsage.cs,
    dat iedereen kan lezen, zodat je kunt nagaan wat het doet.
  - Alleen met "Only while Claude runs" aan: elke 10 seconden kijkt hij
    welke programma's draaien, alleen of claude.exe, Code.exe of
    "Code - Insiders.exe" draait, en bij claude.exe of het om de
    browserkoppeling van Claude in Chrome gaat. Die controle blijft op
    deze computer; er wordt niets over verstuurd.
  - Bij een verlopen token start hij claude.exe om de login te laten
    vernieuwen (zie "Automatisch vernieuwen van de login"). Het vernieuwen
    zelf doet Claude Code; de widget leest of schrijft geen
    vernieuwtoken.
  - Hij bewaart zijn instellingen (opgeslagen positie, de keuzes in het
    menu, het vernieuwmodel, het getoonde account en de accountnamen) in
    het register:
        HKEY_CURRENT_USER\Software\ClaudeUsageWidget
    en "Start with Windows" als de waarde ClaudeUsageWidget in:
        HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run
  - install.ps1 voegt één hook toe aan
        %USERPROFILE%\.claude\settings.json
    en laat de rest van dat bestand inhoudelijk ongemoeid.


VERWIJDEREN
-----------
Waar: Verkenner.

1. Typ %LOCALAPPDATA%\ClaudeUsageWidget in de adresbalk van Verkenner en
   druk op Enter.
2. Dubbelklik op "Uninstall Claude Usage Widget".
3. Een zwart venster legt uit wat er verwijderd wordt. Druk op een
   toets om door te gaan, of sluit het venster om te annuleren.

Dit stopt de widget, haalt de hook uit settings.json (met reservekopie),
haalt het starten met Windows weg, verwijdert het programma, het
logbestand, de mappen van extra accounts en het verwijderbestand zelf,
ruimt de map op en wist de opgeslagen instellingen. Claude Code zelf, en
zijn eigen login, blijven staan.

Heb je de gedownloade map nog? Dan doet dubbelklikken op uninstall.cmd
daarin hetzelfde. Met de hand, in PowerShell in die map:

    powershell -NoProfile -ExecutionPolicy Bypass -File .\uninstall.ps1


BEKENDE BEPERKINGEN
-------------------
  - De gegevens komen van https://api.anthropic.com/api/oauth/usage. Dat
    is geen officieel gedocumenteerde interface van Anthropic. Hij kan
    zonder aankondiging veranderen of stoppen.
  - Getest met Claude Code 2.1.326. De vernieuwingsaanroep gebruikt
    opties van recente versies; met een oudere versie kan hij mislukken
    ("auto-renew failed" met de reden). Werk de terminalversie bij met
    "claude update"; VS Code werkt zijn extensie zelf bij.
  - Automatisch vernieuwen is getest met een geldig token. Het moment
    waarop een echt verlopen token wordt vernieuwd, was bij het schrijven
    nog niet getest. Controleer na de eerste keer renew.log. Vernieuwen
    bij een volle limiet is getest met een nagebootste claude.exe, niet
    met een echt volle limiet.
  - Staat de omgevingsvariabele ANTHROPIC_API_KEY blijvend ingesteld op
    je computer, dan gebruikt Claude Code die sleutel voor de
    vernieuwingsaanroep in plaats van je login ("In non-interactive mode
    (-p), the key is always used when present",
    https://code.claude.com/docs/en/authentication). De aanroep wordt dan
    op die sleutel gefactureerd en vernieuwt je login niet. Zet
    automatisch vernieuwen in dat geval uit.
  - De Fable-meter leest de aparte weeklimiet voor Fable uit hetzelfde
    antwoord van de server ("limits", soort "weekly_scoped"). Bij een
    Pro-abonnement, dat geen aparte Fable-limiet heeft, is het echte
    antwoord nagekeken en toont het paneel "Fable: no separate weekly
    limit on this plan". De meter zelf is getest met een voorbeeld-
    antwoord, nog niet met een echt abonnement met Fable-limiet. Heeft
    een abonnement andere aparte weeklimieten (bijvoorbeeld per model),
    dan toont de widget die ook, met de eerste letter van de modelnaam.
  - Het starten via de hook is getest met Claude Code in PowerShell en
    met het Claude-paneel in VS Code (widget binnen ongeveer 3 seconden).
    Volgens de documentatie van Claude Code werken hooks ook in de
    desktop-app; dat is niet apart getest.
  - Andere programma's die settings.json herschrijven (bijvoorbeeld een
    plugin) kunnen de hook weghalen. De widget start dan nog steeds met
    Windows; alleen het opnieuw starten na "Exit" gebeurt dan niet meer.
    Dubbelklik opnieuw op install.cmd om de hook terug te zetten.
  - Dat de widget zichtbaar blijft als het Startmenu openstaat, hangt af
    van hoe Windows 11 de taakbalk en de vensters die erbij horen boven
    het Startmenu uittilt. Microsoft heeft dat niet gedocumenteerd; het is
    getest op Windows 11 versie 26H2 (build 26300). Verandert een
    Windows-update dit, dan kan de widget weer verdwijnen zolang het
    Startmenu openstaat; hij komt terug zodra het Startmenu dichtgaat.
    Het herstarten van de taakbalk is met deze versie niet opnieuw
    getest.
  - De widget meet de ruimte op de taakbalk met UI Automation (de
    toegankelijkheidslaag van Windows). Hij kijkt opnieuw als er een
    venster opent of sluit, en verder elke 20 seconden; na het vastmaken
    van een app kan het dus tot 20 seconden duren voordat de widget zich
    aanpast. Past zelfs het kleine vierkantje niet, dan bedekt hij nog
    een stukje van de laatste taakbalkknop. Getest op Windows 11 met een
    gecentreerde taakbalk.
  - Meerdere accounts zijn getest met een nagebootste claude.exe en een
    nagebootste server: toevoegen, het loginvenster, wisselen, hernoemen,
    verwijderen, en vernieuwen in de eigen map van het account. Inloggen
    met een echt tweede account was bij het schrijven nog niet getest.
    Of je met hetzelfde account op twee computers tegelijk ingelogd kunt
    zijn (bijvoorbeeld hier en via extern bureaublad op een andere
    computer), staat niet in de documentatie van Anthropic.
  - Op werkapparaten kan beleid onondertekende programma's blokkeren
    (programma's zonder digitale handtekening van een uitgever, zoals
    deze).
  - Met "Only while Claude runs": blijft de Claude-app na het sluiten
    van zijn venster op de achtergrond draaien (bij de pictogrammen
    naast de klok), dan blijft de widget open. Sluit de app dan helemaal
    af via zijn pictogram naast de klok. De browserkoppeling van Claude
    in Chrome (claude.exe met "--chrome-native-host") telt bewust niet
    mee: die draait de hele dag zolang je browser openstaat.
