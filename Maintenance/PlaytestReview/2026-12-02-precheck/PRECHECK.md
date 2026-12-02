# Tester build se pehle cross-check — 2 Dec 2026

Sab Unity Editor mein, alag (isolated) test save par. Asli ads, purchases, Tenjin aur Firebase delivery sirf phone par check ho sakti hai.

## Natije

| Check | Natija | File |
|---|---|---|
| Full Gameplay Review (pehli excavation, refinery, trucks, upgrades, cart, saare sheets, reward screen, balance) | COMPLETE, 129 PASS (funnel events ke 2 checks ke saath) | `FullGameplay.txt` |
| Save compatibility (purane save versions, migration) | COMPLETE, 130 checks | `SaveChecks.txt` |
| Intro + camera + store + offline gate + retry | COMPLETE, 28 PASS | `QuarryIntroVerification.txt` |
| Service unit checks (IAP grant/duplicate, reward ad cash, consent timeout, telemetry queue, purchase recovery) | 21 PASS | `QuarryServiceChecks.txt` |
| Services smoke (auto start, internet jaane par gate + pause, wapas aane par gate hatna, store ready, MAX ready, reward ready) | 4 PASS | `QuarryServiceSmoke.txt` |
| Android account config (IAP IDs, Play public key, google-services.json package, Firebase, MAX key + ad units, AdMob app ID, Tenjin key, privacy URL) | Verified | `QuarryServiceValidation.txt` |
| Ad countdown (5..1 phir band) | Probe se dekha | `../2026-12-02-margins/AdCountdown.png` |

Build settings: package `com.peri.games.bulldozer.mining.crush.dig.game`, IL2CPP, ARM64, min SDK 25, target Auto,
portrait, custom keystore mojood, development build OFF, APK (bundle OFF), Swappy ON.

## Is check mein kya theek kiya
- **Firebase dependencies tooti hui mili (theek kar di):** project ka services check `Force Resolve` chala kar turant Play mode
  mein jata tha; resolver beech mein ruk kar Firebase Analytics + Crashlytics ki AAR files `Assets/GeneratedLocalRepo` se
  hata deta tha aur `gradleTemplate.properties` se `android.useAndroidX/enableJetifier` nikal deta tha. Isse Android build
  fail ho sakta tha. Resolver Edit mode mein dobara poora chalaya; sab files commit wali halat mein wapas. Runner ab smoke
  run mein resolver nahi chalata.
- **Internet gate + purchase panel** ab game ke style mein (card, warning icon, amber button, ghoomta indicator).
  `Assets/Resources/QuarryOverlayArt.asset` se art aati hai, is liye main menu par bhi sahi dikhta hai.
- **Store text galat tha:** "Removes automatic ads between excavation rounds" -> ab "Removes the automatic ads that play
  during your shifts" (ads timer se gameplay mein aate hain).
- **Intro test** naye cinematic timing (3.2s + 1.6s) par update.
- **Funnel analytics** add: pehle hit se excavation 10 tak 14 numbered steps + delivery, upgrade, task bonus, reward
  video, FPS fallback events. List aur Firebase funnel ka tareeqa: `Maintenance/Analytics/FunnelEvents.md`.

## Phone par zaroor check karein (Editor mein mumkin nahi)
1. **Ads:** pehla interstitial ~90s gameplay ke baad, countdown 5..1, ad band hone ke baad game wapas. Store ka "WATCH VIDEO +$50".
   `testDeviceAdvertisingIds` khali hai — testers ke phone ke GAID daalein ya MAX dashboard mein test mode, warna
   testers ke clicks se AdMob/MAX account ko invalid-traffic ka khatra.
2. **IAP:** products Play Console mein active hon aur tester account license-tester ho. Remove Ads ke baad interstitial band;
   $1,000 cash milna; Restore Purchases.
3. **Consent (EU/UK):** pehli launch par UMP form. Settings mein ab ad privacy entry nahi hai.
4. **Firebase:** DebugView mein events (`quarry_round_complete` waghaira); Crashlytics dashboard mein session.
5. **Tenjin:** dashboard par install/session (sirf release-signed ya Tenjin test device par).
6. **Internet:** airplane mode -> gate + game ruke; wapas on -> khud chale; Retry button.
7. **Feel:** 60 FPS, garmi/battery, haptics, notch phones par HUD, aur sheets ke peeche dim (Editor mein kamzor dikhta tha).

## Note
- `bundleVersion` 0.1.0 -> 1.0 uncommitted hai (shayad aapne build ke liye kiya). versionCode abhi 1; Play internal testing
  par har upload ke saath badhana hoga.
- Unity Logs Viewer (`Reporter`) build mein hai — tester build ke liye theek, release se pehle hatana.
- Purana `TruckDeliveryVerification` test aaj ke loading flow se mel nahi khata (build par asar nahi).
