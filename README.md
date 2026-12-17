# Hand Gesture Recognition Games

Games on controller-free hand interaction using Meta Quest3. The Quest 3 demo pairs an interactive art gallery with a five-round gesture reaction game. Both experiences run in one Unity application with gesture recognition on the headset.

| Art Gallery | Gesture Reaction |
| --- | --- |
| ![First-person view of the headset gallery](docs/media/gallery.jpg) | ![Gesture reaction results in the headset](docs/media/reaction.jpg) |
| Browse six artworks, open artwork details and save favourites. | Hold an open palm, wait for the cue and match the requested pose. |

The screenshots are from the final headset recording. The public Unity project uses the built-in procedural gallery room. The recorded concrete corridor was created by Davide Tirindelli and sourced from [Blendkit](https://www.blendkit.com/asset-gallery-detail/91262dec-f97b-489d-a3f9-917cc11f615c/) under its Royalty Free terms.

## What the project built

- **On-headset gesture recognition.** Meta Quest hand tracking supplies joint data. A C# adapter maps it to 21 landmarks, and a rule-based engine uses joint geometry and temporal state to recognize Single Click, Thumbs Up, Thumbs Down, Number 1–3 and Swipe Left/Right.
- **Two experiences in one headset app.** The demo hub uses the same gesture input as the experiences. A gaze-held Home control returns the player to the hub.
- **A separate camera-based tracking pipeline.** The [UmeTrack with YOLO OBB ROI repository](https://github.com/ShiyiNinini/Umetrack-with-YOLO-roi) documents the T265 stereo research track. It uses YOLO OBB to find hands and seed or recover UmeTrack, with live and recorded input. The final Quest app gets its joints from the headset SDK and runs independently of that pipeline.

| Layer | Technology |
| --- | --- |
| Headset and tracking | Meta Quest 3, Meta XR SDK, Unity XR Hands and OpenXR |
| Gesture recognition | C#, joint geometry, state machines and head-relative swipe handling |
| Experiences | Unity 6, URP, TextMesh Pro and Android ARM64 |
| Stereo research pipeline | Intel RealSense T265, Python, Ultralytics YOLO OBB, PyTorch, OpenCV and UmeTrack |

## Watch the Quest demo

[Download the headset recording (MP4)](https://github.com/ShiyiNinini/Hand-Gesture-Recognition-in-AR/releases/download/quest-demo/quest-demo.mp4). The clip shows Art Gallery, a five-round Gesture Reaction session and the return to the demo hub.

The hub uses Number 1 for Art Gallery, Number 2 for Gesture Reaction, or swipe to change the selection. Single Click confirms. Inside either experience, look at **Home** for about two seconds to return.

## Build and run on Quest 3

1. Install Unity **6000.6.4f1** with Android Build Support, Android SDK & NDK Tools and OpenJDK.
2. Clone the repository and open [quest-unity](quest-unity) in Unity Hub. Let Unity import the packages and select Android as the active build platform.
3. Select **FYP → Local Demo Hub → Build APK**. The menu checks the three demo scenes and writes `quest-unity/Builds/QuestLocalDemoHub.apk`.
4. With Developer Mode and USB debugging enabled on the headset, install the APK and launch **Gesture Demo Hub**.

```sh
adb install -r quest-unity/Builds/QuestLocalDemoHub.apk
```

The public checkout passed static scene and asset checks. A fresh APK build and headset run of this checkout are pending.

## Explore the source

| Path | Contents |
| --- | --- |
| [Demo scenes](quest-unity/Assets/Scenes/GestureDemo) | `QuestLocalDemoHub`, `QuestGalleryLocal` and `QuestReactionHubLocal` are the scenes used by the recorded demo. |
| [Gesture engine](quest-unity/Assets/Scripts/LocalGestures) | Pose rules, temporal handling and gesture state. |
| [Hand adapter](quest-unity/Assets/Scripts/MetaToUmeTrackAdapter.cs) | Converts Quest hand joints into the landmark order expected by the classifier. |
| [Reaction game](quest-unity/Assets/Scripts/ReactionGame) | Ready pose, randomized cue, response timing and round results. |
| [Build and checks](quest-unity/Assets/Editor/QuestLocalDemoBuild.cs) | Builds the Android hub and validates the three-scene setup. |

The recorded demo shows the interactions and a sample reaction session. The reported time is measured from cue submission in Unity to gesture confirmation. It includes recognition time.

Artwork source and public-domain information are listed in the [gallery catalogue](quest-unity/Assets/Resources/GalleryArtworks/catalog.json).
