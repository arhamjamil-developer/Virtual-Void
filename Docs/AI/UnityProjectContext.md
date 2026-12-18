# Virtual Vibes

Inspected 2026-12-18 against 0ca50ca and the wardrobe changes. Unity 6000.3.13f1, Windows standalone active. ProjectSettings/EditorBuildSettings.asset enables only Assets/Scenes/MainPark.unity. GraphicsSettings and Assets/Settings/PC_RPAsset select URP. Both input backends are enabled.

Assets/Scripts uses Assembly-CSharp, global namespace, partial ParkGames behaviours with legacy Input and IMGUI. VibesMenu controls Cinemachine 2.10 and the Invector player. VibesStyle handles URP 17.4 effects and reads uGUI health and stamina. ParkMap renders separately. ParkLink handles a two-player local network session, distinct from the Convai integration.

## Wardrobe

VibesInterface draws the menu and shared controls. VibesWardrobe uses the Male City Pack pieces on the existing player and the matching first people prefab. Keep these rigs compatible. VV.Outfit.v1 is a local PlayerPrefs string of numeric piece IDs ordered by hat, glasses, hair, facial hair, face, torso and legs. A hat hides the selected hair until removed. The outfit is local and does not change ParkLink packets.

## Checking the flow

1. Open MainPark in Play Mode. Choose Customize and change hats, glasses, hair and clothing. Check the face close-up and rotate the model.
2. Use Back and reopen Customize to verify edits were discarded. Change the outfit, save it and restart Play Mode.
3. Check the saved items in the preview, free roam and cycle race. Verify settings and lobby navigation still work.

Packages/manifest.json and packages-lock.json include Test Framework 1.6 and AnkleBreaker MCP. Local bridge state and Play Mode verified. No first-party test assembly or target device matrix identified.
