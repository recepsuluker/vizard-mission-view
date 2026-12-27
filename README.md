<h1 align="center">Vizard with Mission View</h1>

<p align="center">
  <b>An unofficial fork of <a href="https://github.com/AVSLab/vizard">AVS Lab's Vizard</a></b> that adds orbit charts, a ground
  track, station passes, eclipses, delta-v and attitude plots to the 3-D view of
  <a href="https://github.com/AVSLab/basilisk">Basilisk</a> simulations.
</p>

<p align="center">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-ISC-blue.svg" alt="License: ISC"></a>
  <img src="https://img.shields.io/badge/Unity-6000.0.68f1-lightgrey" alt="Unity 6000.0.68f1">
  <img src="https://img.shields.io/badge/tested%20on-Windows-lightgrey" alt="Tested on Windows">
  <a href="https://github.com/recepsuluker/basilisk-mcp"><img src="https://img.shields.io/badge/works%20with-basilisk--mcp-5598e7" alt="Works with basilisk-mcp"></a>
</p>

<p align="center">
  <a href="Documents/MissionView/mission-view.mp4"><img src="Documents/MissionView/mission-view.gif" width="100%" alt="Mission View playing a Hohmann transfer: orbit, ground track, night side and spacecraft"></a>
</p>
<p align="center"><sub>A Hohmann transfer from 400 to 1000 km, simulated with Basilisk.
<a href="Documents/MissionView/mission-view.mp4">Watch the full video</a> (1 min, 8 MB), recorded with the program's own video button.</sub></p>

> **This is not an official release.** Vizard is made by the Autonomous Vehicle Systems (AVS) Lab at the University of
> Colorado Boulder. This fork is a community project, not affiliated with or endorsed by the lab. For the official
> program go to the [Vizard download page](https://avslab.github.io/basilisk/Vizard/VizardDownload.html), and please
> report problems with Mission View to [basilisk-mcp](https://github.com/recepsuluker/basilisk-mcp/issues), not to the lab.

**Contents:** [Why](#why) · [The four views](#the-four-views) · [Controls](#controls) · [Get started](#get-started) ·
[What your recording needs](#what-your-recording-needs) · [How it is computed](#how-it-is-computed) ·
[Limits](#limits) · [The code](#the-code) · [Credits](#credits-and-licenses) · [Original README](#the-original-vizard-readme)

## Why

Vizard shows *what* a spacecraft does. To see *why*, you usually go back to Python and plot altitude, look up the burn
times, or compute when a station sees the satellite. Mission View puts those answers around the 3-D scene and keeps them
on the same clock: click a burn on the timeline, and the scene, the charts and the map all jump to it.

It reads the `.bin` files that Basilisk's `vizInterface` already writes. No change to the simulation is needed.

## The four views

### Orbit

<img src="Documents/MissionView/orbit.jpg" width="100%" alt="Orbit view: the Earth with orbit line, orbital state, altitude and speed charts, burns and the event timeline">

| Where | What it shows |
|---|---|
| Left | the bodies, the ground stations with their number of passes, and switches for every line in the scene |
| Center | the Earth with day and night side, city lights and atmosphere; orbit, flown path, ground track, burns and velocity |
| Right | altitude, speed, latitude and longitude, orbital elements, altitude and speed over the run, delta-v per burn |
| Bottom | a timeline with one lane each for burns, eclipses and station passes |

<table>
  <tr>
    <td width="50%"><img src="Documents/MissionView/night.jpg" alt="The spacecraft over the night side with city lights"></td>
    <td width="50%"><img src="Documents/MissionView/spacecraft.jpg" alt="Close view of the spacecraft over East Africa"></td>
  </tr>
  <tr>
    <td><b>Eclipse.</b> The Sun's direction follows the date of the run, so the night side is where it should be.</td>
    <td><b>Close view.</b> A detailed satellite replaces the block model. It is only a picture; its parts say nothing about your spacecraft.</td>
  </tr>
</table>

### Ground

<img src="Documents/MissionView/ground.jpg" width="100%" alt="Ground view: world map with ground track, station circles, and a table of passes and eclipses">

The ground track on a flat map, with the area each station can see. The table lists every pass and eclipse with start,
end, duration and highest elevation. Set the lowest useful elevation with **−** and **+**, click a row to jump there, or
save the table with **Export CSV**.

### Attitude

Attitude parameters and body rate over the run, plus the angle of each body axis to nadir and to the Sun. This answers
questions such as *"was the camera pointing down during the pass?"*

### Delta-V

<img src="Documents/MissionView/delta-v.jpg" width="100%" alt="Delta-V view: table of two burns with components and propellant">

Every burn with its time, size, prograde, radial and normal parts and propellant, and the totals of the run.

## Controls

| To do this | Use |
|---|---|
| Watch from a frame that stands still, turns with the Earth, or moves with the spacecraft | **Inertial · Earth-fixed · Hill**, top left of the scene |
| Look at the planet, at the spacecraft, or around from where you are | **Earth · Spacecraft · Free**, top right of the scene |
| Jump to the previous or next event | the arrows next to play |
| Jump to any moment | click the timeline, a chart or a table row |
| Show only the scene, for a talk or a picture | **Presentation**; *Esc* ends it |
| Save a picture or a video | **Save image** and **Record video**; files go to the `Vizard` folder in your pictures and videos |

All of Vizard's own menus are still there.

## Get started

You need Windows 10 or 11 (64-bit). Nothing has to be installed.

1. **Download** [VizardMissionView-Windows64.zip](https://github.com/recepsuluker/vizard-mission-view/releases/latest/download/VizardMissionView-Windows64.zip)
   (146 MB) from the [releases page](https://github.com/recepsuluker/vizard-mission-view/releases).
2. **Unzip it into your home folder** (`C:\Users\<you>`), so that you get `VizardMissionView\VizardMissionView.exe`. It can
   sit next to the official Vizard.
3. **Start** `VizardMissionView.exe`. The program is not signed, so Windows may say *"Windows protected your PC"*. If you
   downloaded it from this page, choose *More info → Run anyway*.
4. **Open a recording.** Choose *Select*, pick a Vizard `.bin` file and start the visualization. Or from PowerShell:

   ```powershell
   & "$HOME\VizardMissionView\VizardMissionView.exe" -loadFile C:\path\to\recording.bin
   ```

No recording yet? Any Basilisk script that saves a Vizard file makes one, and basilisk-mcp makes one for every run.

### With basilisk-mcp

[basilisk-mcp](https://github.com/recepsuluker/basilisk-mcp) runs Basilisk scripts from a browser dashboard or from a
chat with Claude. When this program is in the folder above, its **Open in Vizard** button (version 0.7.0 or newer) uses it. The picture at the top
is the dashboard's `starter_hohmann.py` with a target altitude of 1000 km.

### Build it yourself

You need [Git LFS](https://git-lfs.com) and **Unity 6000.0.68f1** (the free Personal license is enough for personal use;
check Unity's terms for yours).

1. Clone the repository. The textures and models come through Git LFS and are large.

   ```bash
   git lfs install
   git clone https://github.com/recepsuluker/vizard-mission-view.git
   ```

2. In Unity Hub choose *Add → Add project from disk* and select the `VizardUnityProject` folder. The first import takes a
   while. If Unity offers to import *TMP Essentials*, accept.
3. Choose *Mission View → Build the Windows program* in Unity's menu bar. The program goes to `VizardMissionView` in your
   home folder and a zip of it to `VizardUnityProject/Logs`. To try it without building, open `VizardStartupScene` and
   press Play.

## What your recording needs

| You see | The recording needs |
|---|---|
| Orbit, charts, orbital elements, attitude, map | nothing special: any Vizard file with a spacecraft and a planet |
| Longitude, passes and eclipses for the real date | the Earth's rotation and the Sun from SPICE, **or** the date of the run |
| Your own ground stations | `vizInterface` locations; otherwise five cities serve as examples |
| Burns and delta-v | burns reported by the script |

The date and the burns come from a small text file, `events.jsonl`, next to the recording. basilisk-mcp writes it when
your script says:

```python
from basilisk_mcp.dash import apply_burn, environment, run

environment("2026-12-25T02:00:00Z")                  # UTC at simulation time 0
sim.InitializeSimulation()
run(sim, 600.0)                                      # coast to the burn
apply_burn(sc, "Burn 1", 600.0, [160.8, 0.0, 0.0])   # prograde, radial, normal in m/s
run(sim, 6000.0)
```

## How it is computed

* **Orbital elements** come from the recorded position and velocity and the planet's gravitational parameter (two-body).
* **Earth's rotation**, if the recording has none, is Greenwich mean sidereal time for the given date. Precession is left
  out, which moves longitudes by about 0.3° in 2026.
* **Passes** use station positions on the WGS 84 ellipsoid and the elevation limit you set.
* **Sun**, if the recording has none, is an analytic position for the date.

## Limits

* Tested on Windows with recorded files. macOS, Linux and live streaming have not been tested.
* Clouds and city lights are decoration, not the weather or the lights of the simulated date. The pictures on this page
  were taken with an earlier cloud picture, so yours will look slightly different.
* Unity's usage statistics, which Vizard's project has switched on, are switched off in this program.
* The Earth has the new look; other planets look as they do in Vizard.
* Mission View is for looking at results. Check numbers that matter against your simulation.

## The code

Everything new is in its own folders. Vizard's scenes and prefabs are unchanged, and six of its scripts have small edits
(55 lines in total).

| Folder in `VizardUnityProject/Assets` | Content |
|---|---|
| `Scripts/MissionView` | the panels, charts, maps, calculations, cameras and the picture and video recorder |
| `Scripts/MissionView/Editor` | the build menu |
| `Resources/Shaders/MissionView` | Earth, atmosphere, Sun, spacecraft and map |
| `Resources/Textures/CelestialBodies/Earth/MissionView` | water, city lights and clouds, with their sources |
| `Resources/Fonts/MissionView` | the two fonts and their licenses |

Start reading at `MissionViewController.cs`: it is added when the main scene loads and builds the rest.

## Credits and licenses

* **Vizard** © Autonomous Vehicle Systems Lab, University of Colorado Boulder, [ISC license](LICENSE). Everything that
  makes this fork useful stands on their work.
* **Mission View** © 2026 Recep Suluker, ISC license.
* **Fonts:** Space Grotesk and JetBrains Mono, SIL Open Font License.
* **Map data:** Natural Earth (public domain). **City lights:** NASA Earth Observatory. Details are in
  [SOURCES.txt](VizardUnityProject/Assets/Resources/Textures/CelestialBodies/Earth/MissionView/SOURCES.txt).

If you publish results made with Basilisk or Vizard, please cite them as the
[Basilisk documentation](https://avslab.github.io/basilisk/) describes.

---

# The original Vizard README

Vizard Overview:
===================================
Vizard is the companion visualization application for the Basilisk spacecraft simulation framework. The purpose of Vizard is to provide an intuitive way to view the results of a simulation scenario. Vizard creates only the objects (spacecraft and celestial bodies), actuators, and instruments included in the scenario while providing some visual tools (orbit lines, pointing vectors, keep out/in cones, etc) to allow the user to evaluate the current results displayed. 


This repository contains the open source Unity Vizard project and documentation and supports building Vizard applications for MacOS, Windows, and Linux platforms. 

VizardUnityProject
-----------------------------------------------------------
Vizard's Unity project.

Cloning Vizard
---------------------------------
1. **Install the Unity Hub.** If not installed on your machine, in your web browser visit:
   
   https://cloud.unity.com/home/organizations/20066127084220/onboarding/post-download?locale=en&code=-FhAVEDtYJJ3vkdQlLptMQ012f&locale=en&session_state=37b2476116825f76831f9c6ebdad70ce7aad257405100dd0b5febc21cabe2f37.714TivAMP2dGdXHX_L5osA004f

   and follow their instructions to install the Unity Hub for your platform on your machine.
2. **Install the Unity6000.0.68f1 LTS editor on your machine.** Vizard is currently based on this Unity Editor version.
   1. In the Unity Hub, click "Installs" on the left side of the panel to see the Installs tab.
   2. Click the "Install Editor" button on the top right.
   3. Click the "Archive" tab at the top of the panel. Click the "download archive link" to go to the Unity Archive website.
   4. On the Unity download archive, make sure Unity 6 is selected and then select "LTS" from the row of options below.
   5. Scroll down to the 6000.0.68f1 (released Feb 18, 2026) and click Install to the right. 
   6. A dialog box will ask to "Open Unity Hub?", click the "Open Unity Hub" button.
   7. Select the desired Unity Editor for your platform. 
   8. A panel will open with "Install Unity 6.0 (6000.0.68f1)" at the top. There will be a list of additional installation options. Select any of the additional downloads shown that are desired. Items to consider:
      - Visual Studio Code
      - Linux Build Support (Mono)
      - Mac Build Support (IL2CPP)
      - Windows Build Support (Mono)
    9. Click Install to have Unity Hub install the Editor and all additional download options. 
    
3. **Check-out the master branch and clone the Vizard repository.** Note that Vizard uses git lfs for texture and model files (see the .gitattributes file for specifics) and cloning will pull down the necessary git lfs files. 
      
6. **Open the Vizard Unity Project.**
   1. Start the Unity Hub.
   2. In the Unity Hub panel, click the "Add" dropdown (top right) and select "Add Project From Disk".
   3. Navigate to inside the Vizard>VizardUnityProject directory and click the "Open" button on the file browser.
   4. In the Unity Hub project list, click on the newly added project to open it.
      (Note: If your installation Unity6000.0 does not match the repository's last used version, the Unity Editor will ask you to confirm opening the project in a non-matching editor, click Yes)
7. **Load the VizardStartupScene in the Unity Editor.** Once the VizardUnityProject has finished importing, type "VizardStartupScene" in the Editor Project search bar (bottom center). Double-click on the VizardStartupScene Unity asset shown in the results to open the scene in the Hierarchy (top left).
8. **Install TMP Essentials Unity Package.** After completing starting the project, click inside the hierarchy and open the StartUpCanvas>Panel>VersionText. This will help force the Unity Editor to pop up the "TMP Importer" panel. Click the "Import TMP Essentials" button to add TextMeshPro UI asset support to the project. After the TMP Essentials have installed, you can close the panel (TMP Examples & Extras and not necessary and can be skipped).
9. **Test local installation.** Press the Play button at the top center of the Unity Editor and in the Game screen, use the "Select" button to navigate to a Basilisk scenario .bin file to confirm successful installation.
10. **Optional: Install C# IDE.** A C# IDE is recommended for script editing. Both Visual Studio and JetBrains Rider have optional packages to support Unity Development. 

Building a Vizard Application with the Unity Editor
---------------------------------
1. In the Unity Editor, open the Build panel (File>Build Profiles)
2. Select the desired target platform from the left-hand list. Note: If the platform you wish to build for is not listed, return to the Unity Hub and install support for the desired platform.
3. Confirm that the VizardStartupScene and the VizardMainScene are checked in the Scene List (right panel). If not:
   1. Select "Scene List" from the left-hand panel.
   2. In the Scene tab, enable both scenes by checking their boxes.  
5. Click "Build" or "Build And Run" to build the app at the location you select. (Note that the first build for each target platform will take a long time as Unity compiles shaders for the platform. Subsequent builds will be much faster. Rebasing the project on a newer release of the Unity Editor will incur the long shader compiles as well.)
6. Note: Users of the Vizard Application will have to install any desired optional Vizard Addressables bundles locally on their machine. They will not be included in the built application.

Optional: Install Crosstales File Browser PRO
---------------------------------
1. If platform-native file browser support is desired, purchase the crosstales File Browser PRO asset from the Unity Asset store:
https://assetstore.unity.com/packages/tools/utilities/file-browser-pro-98713?_ga=2.91810076.784070175.1623179805-396823333.1600266143&_gl=1*1dgp1sa*_ga*Mzk2ODIzMzMzLjE2MDAyNjYxNDM.*_ga_1S78EFL1W5*MTYyMzI2NzQ0Ny44LjAuMTYyMzI2NzQ0Ny42MA..&utm_source=partnerize&clickref=1110l35YyIPA&utm_medium=affiliate&utm_campaign=unity_affiliate
2. In the Unity Editor, open the Package Manager (Window>PackageManager). Make sure the Editor is not in Play-mode.
3. In the PackageManager panel, click on "My Assets" in the list on the left side.
4. Click on "File Browser PRO"
5. In the right panel, click "Import 2024.1.1 to project" (or newer version, if available and desired)
6. In the "Import Unity Package" panel that opens, click the "Import" button (bottom right). Note: It is recommended you import the entire File Browser PRO package unless you are familiar with its contents.
7. The "FB PRO" panel will pop up. Close the FB PRO panel.
8. Open the Unity Player Settings by navigating to Edit>Project Settings. Click on "Player" in the left-hand list.
9. Scroll down to the Scripting Define Symbols in the Player Settings. Click the + button and type "USE_NATIVE_FILE_BROWSER" into the newly added space. Click "Apply".
10. Press Play in the UnityEditor and then "Select" to test the newly added platform native file browser.

Optional: Install HD Materials and other optional Vizard Addressables bundles assets
---------------------------------
The atmosphere shader materials available for Earth, Mars, and Venus are available as part of the Vizard_HD_Materials bundle at:

   https://avslab.github.io/basilisk/Vizard/VizardDownload.html
   
1. Download any optional Vizard Addressables asset bundles from the above webpage. Important: They are platform-specific, so take care to download the correct version for your machine.
2. Unzip the downloaded archive and install the four files contained in the bundle into the  ~/Vizard/Resources/Custom Models/ directory on your machine. Note that the files must be installed at the root level of that directory to be found by Vizard.
   
   **Windows path:**
   
   `C:/Users/user_name/AppData/LocalLow/Vizard/Vizard/Resources/CustomModels`

   **Linux path:**
   
   `/home/user_name/.config/Unity3d/Vizard/Vizard/Resources/CustomModels`

   **MacOS path:**
   
   `/Users/user_name/Library/Application Support/Vizard/Vizard/Resources/CustomModels`

4. Repeat for any additional Vizard Addressable bundles desired.

Optional: Configure Vizard for Virtual Reality (Windows Only)
---------------------------------
Vizard has been configured to run with the Unity Open XR packages and is currently in use with Meta Quest 2 and Quest 3 headsets. The Meta Horizon Link application must be installed on your Windows machine and your Quest headset must have developer mode enabled. 

To enable the Virtual Reality implementation of Vizard in the Vizard Unity Project:
1. Open VizardUnityProject in the Unity Editor.
2. **Install XR Packages** 
    1. Open the Unity Package Manager panel (Window>Package Manager).
    2. Select "Unity Registry" from left-hand list.
    3. In the list of available packages, select "XR Interaction Toolkit".
    4. In the information panel (right) showing the XR Interaction Toolkit package details, click "Install". 
    4. Next, in the list of available Unity Registry packages, select "XR Plug-In Management".
    5. In the information panel (right) showing the XR Plug-In Management package details, click "Install". 
    6. Close the Unity Package Manager.
3. **Enable OpenXR in XR Management Plugin**
    1. Open the Project Settings panel (Edit>Project Settings)
    2. Select "XR Plug-In Management" in the left-hand list.
    3. Check the "OpenXR" option in the list of Plug-in providers.
    4. Confirm that "Initialize XR on Startup" is enabled above the list of Plug-in providers.
4. **Add the VIZARD_OPENXR compile argument**
    1. Select the "Player" settings in the left-hand list of the Project Settings panel.
    2. Scroll down to the Scripting Define Symbols in the Player Settings. Click the + button and type "VIZARD_OPENXR" into the newly added space. Click "Apply".
5. **Add VizardVR_MainScene to Scene List**
    1. Open the Build Profiles panel (File>Build Profiles).
    2. Select "Scene List" from the left-hand list.
    3. In the Scene List tab, check the "Scenes/VizardVR_MainScene" checkbox. Optional: Disable the 2D main scene by unchecking "Scenes/VizardMainScene".
6. **Connect Quest headset**
    1. Open the Meta Horizon Link app.
    2. Connect your Quest headset to your machine via physical cable (preferred) or Bluetooth and enable the Link. The headset should display a white waiting room.
    3. Press Play on the Unity Editor on your desktop. You will need to navigate selecting a playback file or connecting a live Basilisk simulation from the Editor window on your desktop. File selection is not currently available inside the Quest headset in Vizard. 
