# NEON SYNDICATE — Unity 6.3 LTS (Auto-Bundled Real 3D Assets + Cloud Build APK)

Complete Unity 6.3 LTS (`6000.3.29f1`) Mobile Forward open-world action sandbox with **automatic real 3D `.glb` asset bundling** for **Unity Build Automation**. You do NOT need a PC and you do NOT need to supply your own 3D assets.

## What Gets Bundled Automatically During Cloud Build
When Unity Cloud Build runs `NeonCloudBuildSetup.PreExport` (and `IPreprocessBuildWithReport`), Unity's cloud build server automatically downloads and embeds these smooth, non-blocky `.glb` models directly into your `.apk`:
- `player_character.glb` — Rigged tactical humanoid (`Soldier.glb`, MIT) with smooth `Idle`, `Walk`, and `Run` skeletal animations.
- `pedestrian.glb` & `cyber_npc.glb` — Rigged city citizens (`Michelle.glb` & `Xbot.glb`, MIT).
- `sports_coupe.glb` — High-detail multi-part Ferrari 458 (`ferrari.glb`, CC-BY 4.0) with Draco decoding (`com.unity.cloud.draco`), separate spinning/steering wheels, steering wheel, glass, and dynamic metallic clearcoat liveries for Sports Coupe, Muscle Car, Police Interceptors (with flashing red/blue lightbars), SWAT Enforcers, and ambient traffic.

## Phone-Only Build Steps
1. Extract this ZIP so `Assets/`, `Packages/`, and `ProjectSettings/` are at the top level.
2. *(Optional)* If using Termux on your phone, you can run `bash fetch_assets.sh` to preview/commit the `.glb` files into GitHub right away—or skip it and let Unity Cloud Build download them automatically.
3. Push the extracted folders to a free GitHub repo.
4. Open `cloud.unity.com` → **DevOps → Build Automation** → connect your GitHub repo (`main` branch).
5. Add an **Android** build target:
   - **Unity Version:** `6000.3 LTS` (Latest `6000.3.x`)
   - **Build App Bundle (.aab):** **OFF** (outputs direct installable `.apk`)
   - **Pre-Export Method Name:** `NeonCloudBuildSetup.PreExport`
6. Click **Build**, then download and install the compiled `.apk` on your phone.
