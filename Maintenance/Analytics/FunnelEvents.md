# Analytics events (Firebase + Tenjin) — 2 Dec 2026

Sab events maujooda outbox se jaate hain (`QuarryOnlineServices.Event`): internet na ho to queue, consent ke hisaab se
Firebase/Tenjin. Code: `Assets/0_ProjectData/Services/QuarryFunnel.cs`. Har event ka ek number parameter `value` hai.

## Funnel steps (har install par sirf ek baar)

| Event | Kab | value |
|---|---|---|
| `funnel_01_intro_done` | Quarry intro khatam/skip | 0 |
| `funnel_02_first_hit` | Pehla pickaxe hit rock par | 0 |
| `funnel_03_first_rock_broken` | Pehla rock toota | 0 |
| `funnel_04_first_pickup` | Pehli stone uthayi | 0 |
| `funnel_05_first_refine_drop` | Pehli baar refinery mein raw stone | 0 |
| `funnel_06_first_collect` | Pehli refined stone collect | 0 |
| `funnel_07_first_load` | Pehli stone loading pad par | 0 |
| `funnel_08_first_delivery` | Pehla truck paid | payment |
| `funnel_09_first_upgrade` | Pehla upgrade khareeda | 0 |
| `funnel_10_excavation_1_done` | Excavation 1 complete screen | 1 |
| `funnel_11_excavation_2_done` / `12_..._3` / `13_..._5` / `14_..._10` | Milestone excavations | round |
| `funnel_tough_rock_seen` | Pehla tough rock hint | round index |
| `funnel_cart_used` | Wheelbarrow pehli baar chalaya | 0 |
| `funnel_store_opened` | Store pehli baar khola | 0 |
| `funnel_reward_video_clicked` | Pehli baar WATCH VIDEO dabaya | 0 |

## Repeatable events

| Event | Kab | value |
|---|---|---|
| `excavation_complete` | Har excavation complete screen | excavation number |
| `quarry_round_complete` | NEXT EXCAVATION (pehle se tha) | next round index |
| `truck_delivered` | Har paid truck | payment |
| `upgrade_pickaxe` / `upgrade_rack` / `upgrade_speed` | Har upgrade | naya level |
| `task_bonus_paid` | Bonus task/contract ka paisa | cash |
| `reward_video_click` | WATCH VIDEO dabaya | reward cash |
| `fps_auto_30` | Phone kamzor par khud 30 FPS | measured FPS |
| `connection_status_changed` | Internet status (pehle se tha) | status |
| `ad_impression`, `quarry_purchase_delivered` | Ads/IAP revenue (pehle se) | revenue |

Firebase ke apne automatic events bhi aate hain: `first_open`, `session_start`, `screen_view`, `app_remove`.

## Firebase mein funnel banana
Analytics > Explore > Funnel exploration > steps: `first_open` -> `funnel_01` -> `funnel_02` ... -> `funnel_10`.
"Open funnel" off rakhein (tarteeb zaroori). Retention: Analytics > Retention (D1/D7).

## Phone par events check karna (DebugView)
```
adb shell setprop debug.firebase.analytics.app com.peri.games.bulldozer.mining.crush.dig.game
```
Phir game kholein: Firebase > DebugView mein events live dikhte hain. Band karne ke liye:
```
adb shell setprop debug.firebase.analytics.app .none.
```

## Editor test
Full Gameplay Review ab check karta hai ke first excavation ke steps (02 se 08, 10, `excavation_complete=1`) chalte hain
aur sahi tarteeb mein (2 Dec: 129 PASS). Editor mein outbox kuch nahi bhejta; review `QuarryFunnel.Recent` padhta hai.
