# Portrait playtest aur improvement guide — 25 Nov 2026

Scripted Editor review (`Bulldozer/Run Full Gameplay Review`), portrait 1080x1920 Game view, isolated save.
Result: **COMPLETE, sab checks PASS** (`FullGameplay.txt`). Editor ki ginti: max 120 batches, 26 SetPass
(pehle run mein 147 / 31). Ye device FPS nahi hai; Android phone par profile karna baqi hai.

## Is round mein kya badla

| Tester point | Change |
|---|---|
| Controls | Floating joystick: screen ke neeche 55% hisse mein kahin bhi touch karo; base ungli ke saath chalta hai. Joystick 180 se 220 units. |
| Hit animation | Swing 1.6x tez (`MinerController.swingSpeed`), swing ke beech ka gap 0.22s se 0.06s. |
| Machine time | Har stone ~2.15s se ~1.0s. Truck loading interval 0.8s se 0.3s. |
| Portrait | Player settings portrait-only. Canvas 720x1280 (match 0.5). Camera distance 5.8 se 8.5, pitch 46 se 50. |
| Truck filling | Blocks poore truck bed par 3x2 grid mein, koi block doosre ke oopar nahi; har block apne slot par ur kar girta hai. |

## Agle improvements (feel ke hisaab se, pehle sab se zyada asar wale)

### 1. Har hit ka "juice" (sab se bara farq) — 26 Nov ko lagaya
Haptics (NiceVibrations, default ON), hit-stop 45/75 ms, rock squash, break par camera shake, pickup aur cash haptic.
Values `MinerMining` ke "Impact feel" Inspector fields mein tune hoti hain. Device par feel check karna baqi hai.
Editor test 26 Nov (`../2026-11-26-hitfeel/`): har hit par hit-stop aur rock squash (~6%) chala; camera sirf impact par hila
(frame jump max ~39 mm, baaqi waqt 0); swing ~0.7s par ek, contact swing ke ~0.3s baad. Full Gameplay Review COMPLETE, 118 PASS.
- **Haptics:** abhi Vibration default **OFF** hai, aur sirf UI confirm par lambi `Handheld.Vibrate` buzz chalti hai.
  NiceVibrations installed hai: har hit par light haptic, rock tootne par medium, aur cash milne par success haptic. Default ON rakhen.
- **Hit-stop:** contact par 40-60 ms ka freeze (sirf player animator aur rock), taake hit bhaari lage.
- **Camera shake:** rock tootne par chhota sa shake (0.1s). Har hit par nahi.
- **Rock punch:** `DOPunchPosition(Vector3.up*.025f)` bahut halka hai. Scale punch (0.92 → 1) zyada nazar aayega.
- **Damage numbers:** hit point par "-1" ya cracks badhne ka feedback.

### 2. Frame rate — 26 Nov ko lagaya
Default ab 60 FPS hai, aur game shuru hote hi (pehle scene se pehle) lagta hai. `QuarryFrameRateGuard` gameplay ke frame time naapta hai:
12s warm-up ke baad agar do lagataar 8s windows mein 45 FPS se kam aaye (kamzor phone ya garmi), to khud 30 FPS par aa jata hai
aur ye yaad rakhta hai. Settings mein label "AUTO / 30 FPS" dikhata hai. Player ki apni choice hamesha chalti hai, aur Reset se
phone dobara naapa jata hai. Android "Optimized Frame Pacing" (Swappy) ON kiya. Guard Editor mein band rehta hai.
Editor test (`../2026-11-26-fps/`): default 60; ~22 FPS simulate karne par 16s mein 30; choice aur reset sahi.
Phone par garmi aur battery ka asar abhi naapna baqi hai. Full Gameplay Review COMPLETE, 118 PASS (Editor: 114 batches, 27 SetPass).
- Default performance **30 FPS (Battery Saver)** hai. 30 FPS par joystick aur camera bhaari lagte hain.
  Default 60 rakhen, aur low-end phone ya garam hone par 30 par aayen (Adaptive Performance package pehle se mojood hai).

### 3. Ore pickup — 26 Nov ko lagaya
Magnet pickup: zameen par tiki ore 2 m ke andar ho to ur kar player (ya cart) tak aati hai, sirf utni jitni bag mein jagah ho.
Ore usi saved `TryCollectDrop` raste se collect hoti hai, aur ek frame mein ek hi save hota hai. Bag beech mein bhar jaye to ore wapas
apni saved jagah par gir jati hai. Inspector: `OreDropSystem` → "Magnet pickup" (`magnetRadius` 2, `magnetSpeed` 9; 0 = band).
Editor test (`../2026-11-26-magnet/`): rock tootne ke 0.87s baad teeno ore bag mein; bag mein 1 jagah par sirf 1 ore aayi;
ur rahi ore bag bharne par wapas zameen par. Full Gameplay Review COMPLETE, 118 PASS.
- `pickupRadius = .72` hai, yani har stone ke bilkul oopar chalna parta hai. Is genre mein **magnet pickup** standard hai:
  ~2 m ke andar ore khud player ki taraf ur kar aaye. Ye akela change mining loop ko bahut smooth kar dega.

### 4. Rewards aur progress — reward screen 1 Dec ko lagaya
Excavation Complete ab poori screen ka celebration hai: 03 sheet ka gold-patti card, trophy pop, "COMPLETE!" bounce, confetti
(ek mesh, apna chhota canvas), bonus aur cash ka count-up coin tick ke saath, aakhir mein cash sound, success haptic aur pulsing
amber NEXT EXCAVATION button. Button thodi der baad active hota hai, taake joystick wali ungli galti se na dabe. Bonus pehle hi save
hota hai; screen sirf dikhati hai. Jingle aur tick abhi code se bane placeholder hain (`QuarryAudio` → `celebration`, `coinTick`).
Layout menu "Bulldozer/Build Excavation Reward Screen" se dobara lagta hai. Review: "reward screen counts the bonus up to the saved cash" PASS.
- **Excavation Complete screen** bahut dim aur grey hai; "NEXT EXCAVATION" button low-contrast brown hai.
  Bright button, cash count-up ($ ginti badhti hui), confetti aur success sound ke saath celebration banayen.
- **Truck order size** `2 + trucks % 4` se 2,3,4,5,2... chakkar mein ghoomta hai; 5 ke baad 2 hona ulta lagta hai.
  Badhti hui ya clearly dikhayi gayi "order" sizes rakhen.
- Truck jaate waqt cash coins ka truck se HUD cash tak urna (RewardCoinFeedback pehle se hai) — isay har delivery par zaroor chalayen.

### 5. Portrait HUD saaf karna — 1 Dec ko lagaya
Naya layout (menu "Bulldozer/Build Portrait HUD", dobara chal sakta hai), screenshots `../2026-12-01-portrait-hud/`:
- Upar sirf pause | cash | settings, uske neeche rocks ki progress bar ("EXCAVATION 2  0 / 24 ROCKS").
- Foreman objective card poori chaurai mein; uske neeche **sirf ek bonus row** (agla adhoora task, phir contract), progress
  line ke saath. Tap se "QUARRY TASKS" sheet mein poori list. Pehli shift ki pehli delivery tak bonus row chhupi rehti hai
  (tab sirf foreman sikhata hai). Shift bonus ("RICH VEINS") round shuru par ek baar notification ban kar aata hai.
- Bag aur Upgrades buttons neeche daayen, cart button ke oopar; upgrade affordable ho to "!" badge.
- Sab modals 680-wide bottom sheet: neeche se slide, dim par tap se band, khulne par HUD chhupta hai. Har page (Settings,
  Pause, Upgrades, Inventory 2 columns, Shop, Privacy, Confirm, Tasks) 620 units chaurai par dobara lagaya.
- Notifications ab upar, objective ke neeche. "REWARD VIDEO" button game font aur amber art ke saath, store sheet ke oopar.
- Full Gameplay Review COMPLETE, 122 PASS (naye checks: ek bonus row, tasks page, reward count-up). Editor: 112 batches,
  24 SetPass (pehle 114 / 27; ek run mein 197 / 44 aaya jo dobara chalane par 112 / 24 raha). Device par naapna baqi hai.
**v2 (1 Dec, tester feedback: "UI behtar nahi, edge-to-edge stretch theek nahi"):** mockup
`../2026-12-01-portrait-hud/mockup.html`, screenshots `../2026-12-01-portrait-hud/v2/`.
- Kuch bhi screen ke kinaron tak nahi khinchta: cash pill beech mein (270), excavation chip beech mein (400, title + count +
  bar), objective card left (540) goal icon ke saath (pickaxe/basket/rock/ingot/cart/upgrade/check), bonus pill (470) cash icon,
  green "+$30" pill aur green bar ke saath. HUD art sirf 01 Gameplay sheet se (ek texture).
- Animations: objective card left se OutBack slide + icon wiggle; excavation bar har rock par smooth fill + chip punch; bonus bar
  fill tween, progress par label punch, naya task slide-in, bonus milne par "+$X" cash tak urta hai; cash count-up + punch;
  notifications amber strip par upar se bounce; har button press par squash; upgrade "!" badge pop/pulse + button nudge;
  sheets OutBack overshoot se aati hain, rows ek ke baad ek (0.035s) upar aati hain; Bag/Upgrade ke neeche steel caption tabs.
- Settings: analytics/consent toggles aur Reset hata diye. Sirf PRIVACY POLICY (URL kholta hai) aur RESTORE PURCHASES.
  Store ka privacy button bhi policy URL kholta hai. Privacy (consent) page ab kahin se nahi khulta.
- Review COMPLETE 120 PASS (privacy page ke 2 checks hat gaye). Editor 109-130 batches, 23-30 SetPass (run ke hisaab se).
  Probe: settings sheet ke rows 0.22s par aadhe aaye hue the (stagger chal raha hai), Play ke dauran koi error log nahi.
- **Tasks panel** top-right mein screen ka ~40% chaura aur bahut khali jagah ke saath hai. Ise collapsible banayen
  (sirf 1 line: agla task + reward), tap par poora khule.
- **Guidance dialog** typewriter text screenshots mein aadha kata reh jata hai ("upgrade your p"). Tap par poora text dikhayen.
- **"REWARD VIDEO LOADING"** toast default font mein aur joystick/cart button ke oopar aata hai. Game font use karen aur upar le jayen.
- World labels "CADDY 0/12" aur player cargo badge ek doosre par chadh jate hain. Ek label chhupa den ya offset karen.
- Popups ke peeche halka dim background (Excavation Complete ki tarah), taake focus rahe.

### 5b. Gol pathar ke cracks aur truck loading — 1 Dec ko theek kiya
Screenshots `../2026-12-01-rocks-truck/`.
- **Cracks:** crack mesh ek unit box ki 5 sides ke hisaab se bana tha, is liye gol pathar (1.14 uncha, gol) par wo neeche
  zameen ke paas hawa mein dikhte the. Ab menu "Bulldozer/Fit Rock Cracks To Surface" har gol pathar mesh (Boulder0-3) ke
  liye wahi shakhon wala pattern pathar ki asal satah par project karta hai (ray vs. triangles, satah se 1.2 cm upar).
  12 patharon par 4 x 3 naye crack meshes (`FractureCracks_BoulderN_stage`). Cube rocks waise hi hain.
- **Truck points:** blocks 0.24 x 0.34 m the aur slots 0.7 x 0.5 m door, is liye bed par chhote bikhre "points" lagte the.
  Ab truck mein blocks 1.6x dikhte hain aur bed ke beech 4 x 2 tight pallet mein, cab ki taraf se bharte hain.
- **Landing feel:** block ab slot par tab hi dikhta hai jab ur ke aane wala block pahunchta hai (pehle turant dikh jata tha aur
  oopar se doosra gir raha hota tha). Udaan faasle ke hisaab se oonchi, slot ki rotation aur size par khatam hoti hai.
  Landing par block squash, truck springs par halka dabta hai, gard ka chhota ring (maujooda chips particles), sound aur
  halka haptic, aur "3/5" counter punch.
- Review COMPLETE 121 PASS; naya check "truck blocks land on their bed slots (36 landings)". Editor 109 batches / 24 SetPass.
- Purana `TruckDeliveryVerification` (LoadTruck se seedha payment) aaj ke loading-pad flow se pehle hi mel nahi khata; chalaya nahi.

### 5c. Truck orders aur pickaxe balance — 1 Dec ko lagaya (`../2026-12-01-balance/`)
- **Orders** (`QuarryBalance.OrderSize`): 2, 2, 3, 3, 3, 4, 4, 4, phir hamesha 5. Pehle `2 + deliveries % 4` se 5 ke baad wapas 2.
  Order bada hone par notification: "BIGGER ORDERS - TRUCKS NOW TAKE 4". Pehle round ke ~38 blocks: 12 se 11 deliveries.
- **Pickaxe** (`QuarryBalance.PickaxeDamage`): 1, 2, 4, 6, 7, 8 … 13 (pehle 1, 2, 3, 4 … 11). 16 HP rock: L2 par 4 swings
  (pehle 6), L3 par 3 (pehle 4). Scene ke rocks par average swings (round 6): L2 2.2 -> 1.8, L3 1.8 -> 1.5. Upgrade sheet aur
  workbench label agla asli damage dikhate hain ("POWER 2 > 4"). Costs nahi badle.
- Review COMPLETE 123 PASS (naye: "truck orders only grow", "pickaxe damage front-loads the first upgrades").
- Dhyan: zyada tar rocks 2-4 HP ke hain, is liye L3 ke baad aksar ek hi hit. Agar baad mein mining bahut aasan lage to baad ke
  rounds mein rock health thodi badhayen.

### 5d. Cinematic camera — 1 Dec ko theek kiya (`../2026-12-01-camera/`)
- **Wajah (naap kar):** intro overview SmoothStep par 0 speed tak rukta tha (0.04 m/s), phir player ki taraf dobara
  chalta tha. Hint shots (refinery / wheelbarrow / workbench) 0.65s mein jaate, 2s bilkul khade rehte, 0.65s mein wapas aate.
- **Intro:** ab ek lagaataar Bezier udaan overview se player ke peeche tak (3.2 + 1.6 = 4.8s), ek ease-in aur ek ease-out;
  aakhir mein seedha follow pose par khatam (koi wapsi blend nahi). Speed beech mein kabhi 0.95 m/s se neeche nahi.
- **Hints:** shot ke dauran 7° orbit + 0.45 m push-in (hold mein 0.14-0.17 m/s, kabhi rukta nahi). Blend 1s + 0.06s/m
  (max 1.8s): workbench shot ki top speed 11.8 se 8.0 m/s.
- **Look:** shot ke dauran upar/neeche 100-unit letterbox bars slide hoti hain; joystick, Bag, Upgrade aur cart button chhup jate hain.
  Shot khatam: bars band, controls wapas (alpha 1), input khula. Review COMPLETE 123 PASS.

### 5e. Har round mein tough rocks — 1 Dec ko lagaya (`../2026-12-01-tough-rocks/`)
- Pehle round 1 ke saare 30 rocks 2-4 HP the; L2 ke baad ~1-2 hit mein sab toot jata tha.
- `ExcavationRules.Tough/ToughHealth`: round 0 mein 6-HP starter rocks mein se ~2 (8 HP); aage har round ~20% rocks tough,
  HP 8 + 2 x round (max 24). Tough rock swings L0/L1/L2/L3/L5: round 1 10/5/3/2/2, round 3 14/7/4/3/2, round 8 24/12/6/4/3.
- Pehchan: ek shared gehra material (har source material ka ek, SRP batcher friendly). Har shift mein pehli baar maarne par
  "TOUGH ROCK! UPGRADE YOUR PICKAXE". Guidance arrow pehle normal rocks dikhata hai (tutorial tough rock par nahi phansta).
- Objective card collapsed: oonchai 72 se 80, heading beech mein, icon disc card ke beech; text ab rims ko nahi chhoota.
  Notification strip: lamba text ab chhota hota hai/ellipsis, bolts ko nahi chhoota.
- Review COMPLETE 127 PASS (round 0 mein zyada hits ki wajah se checks badhe). Editor 109 batches / 25 SetPass.

### 5f. Ad countdown ka naya look — 1 Dec (`../2026-12-01-ads/`)
- Interstitial: har 90s asli gameplay ke baad (app focus mein, koi menu/cinematic/store nahi), 5s countdown phir ad; Remove Ads,
  bina consent ya offline par nahi. Rewarded sirf Store mein (+$50).
- Countdown pehle Arial font ka kala dabba tha screen ke beech. Ab amber strip (notification art) objective stack ke neeche:
  "AD BREAK IN" + bara number jo har second punch aur coin tick karta hai; aate waqt OutBack pop. Probe: 5,4,3,2,1 phir band.
- Editor mein window focus na ho to countdown jaan bujh kar nahi chalta (GameplayMoment ko Application.isFocused chahiye).
- Abhi baqi (salah): interstitial ko delivery / Next Excavation jaise waqfe par le jana; reward screen par "2x bonus" rewarded;
  testDeviceAdvertisingIds bharna; Mediation Debugger ko test build mein chhupe button se jodna; EEA ke liye ad privacy entry.

### 6. Rock health
- Baad ki shifts mein rocks 16 HP tak jate hain, aur level 0 pickaxe 1 damage deta hai: 16 swings (~10s) ek rock par.
  Pickaxe upgrade ka faida zyada mehsoos karwane ke liye pehli 2-3 upgrades par damage jump bara rakhen.

## Abhi verify nahi hua
- **Aadha-transparent dim Editor screenshots mein game par nahi lagta.** 1 Dec probe: kala Image 0.6 alpha par 3D game ke pixel
  bilkul nahi badalte (UI panel ke pixel sahi gehre hote hain); 0.8 par game ~50%, 0.9 par ~25%, 1.0 par poora kala. Render scale 1
  aur HDR off karke bhi yahi. Is liye sheets aur reward screen ke peeche game screenshots mein roshan dikhta hai. Phone par dekhna hai:
  agar wahan bhi aisa ho to UI blending/URP setting ki jaanch chahiye (ye pehle se tha, naye UI se nahi aaya).
- Android device par feel, FPS aur garmi.
- Notch wale phones par safe area aur HUD (Editor mein sirf 1080x1920 dekha).
- Lambe phones (20:9) par camera framing.
- Review ki ek check flaky hai: "UI closes and releases input: inventory" 26 Nov ko 5 mein se 2 runs mein fail hui. Akele
  chalane par ye kabhi fail nahi hui. Agli baar fail ho to report mein `ui=`, `modalBusy=`, `mouse=`, `keys=` aur `tweens=` likhe
  aayenge, jin se pata chalega ke modal ki close animation ruki ya koi input daba hua tha.
