# 🌙 Whispering Shadows

A **first-person horror game** built in Unity featuring atmospheric exploration, supernatural encounters, and survival mechanics. Navigate through eerie environments, collect keys, avoid the malevolent ghost, and escape before it's too late.

![Unity](https://img.shields.io/badge/Unity-2021+-black?logo=unity)
![C#](https://img.shields.io/badge/C%23-9.0-blue?logo=csharp)
![License](https://img.shields.io/badge/License-MIT-green)

---

## 🎮 Game Features

### Core Gameplay
- **First-Person Exploration**: Smooth character movement with mouse-look controls
- **Key Collection System**: Find 3 hidden keys scattered throughout the haunted environment
- **Interactive Objects**: Doors, items, and environmental elements you can interact with
- **Code-Based Exit**: Enter the correct code (371) to unlock the final door after collecting all keys

### Horror Elements
- **👻 Ghost AI**: Intelligent supernatural entity that hunts the player
  - Dynamic appearance/disappearance with fade effects
  - Audio whispers and environmental sounds
  - Attack mechanics with cooldown system
  - Particle effects and atmospheric lighting
  
- **🔦 Flashlight System**: Navigate dark areas with limited visibility
- **Atmospheric Audio**: Immersive soundscapes and horror effects
- **Environmental Storytelling**: Flooded grounds, abandoned structures, and eerie ambience

### Technical Features
- **Modular Script Architecture**: Clean, reusable components
- **Game Manager System**: Centralized game state management
- **Inventory System**: Track collected keys and items
- **UI Controller**: On-screen messages, key counter, and game state feedback
- **Scene Management**: Smooth transitions between menu, game, and end scenes
- **Auto-Setup Tools**: Automated configuration scripts for rapid development

---

## 🛠️ Technical Stack

- **Engine**: Unity 2021+ (Universal Render Pipeline)
- **Language**: C# 9.0
- **Input**: Unity Input System (new) + Legacy Input Manager (fallback)
- **Rendering**: URP (Universal Render Pipeline)
- **Audio**: Unity Audio System with spatial sound
- **Assets**: 
  - Dnk_Dev Asset Pack
  - Horror Starter Pack
  - Flooded Grounds Environment
  - JC Stylized Modular Characters
  - NewPunch Animation System

---

## 📁 Project Structure

```
Assets/
├── Scripts/                    # Core game logic
│   ├── GameManager.cs         # Singleton game state controller
│   ├── PlayerController.cs    # First-person movement & camera
│   ├── PlayerInteract.cs      # Raycast-based interaction system
│   ├── GhostController.cs     # Ghost AI and visual effects
│   ├── GhostAttack.cs         # Ghost combat mechanics
│   ├── Inventory.cs           # Key collection tracking
│   ├── UIController.cs        # HUD and on-screen messaging
│   ├── KeyItem.cs             # Collectible key behavior
│   ├── DoorLock.cs            # Exit door with key/code requirement
│   ├── Flashlight.cs          # Light toggle system
│   ├── SceneLoader.cs         # Level transition manager
│   ├── Audio/                 # Audio management scripts
│   ├── Interactables/         # Interactive object components
│   ├── Triggers/              # Event trigger systems
│   └── UI/                    # User interface scripts
│
├── Scenes/                    # Game levels
│   ├── WhisperingShadows.unity # Main game scene
│   ├── Main.unity             # Primary gameplay level
│   └── SampleScene.unity      # Testing environment
│
├── Prefabs/                   # Reusable game objects
├── Materials/                 # Textures and shaders
├── Animations/                # Character and object animations
└── Audio/                     # Sound effects and music

ProjectSettings/               # Unity configuration
Packages/                      # Unity package dependencies
```

---

## 🚀 Getting Started

### Prerequisites
- **Unity 2021.3 LTS** or later
- **Visual Studio 2019/2022** or compatible C# IDE
- **Git** (for version control)

### Installation

1. **Clone the repository**:
   ```bash
   git clone https://github.com/Arrrzushi/-whispering-shadows.git
   cd whispering-shadows
   ```

2. **Open in Unity**:
   - Launch Unity Hub
   - Click "Add" → Select the cloned folder
   - Open with Unity 2021.3 LTS or compatible version

3. **Wait for compilation**:
   - Unity will import all assets and compile scripts
   - Check the Console for any errors

4. **Configure the scene** (if needed):
   - Open `Assets/Scenes/WhisperingShadows.unity`
   - Use `AutoSetupKeys` script to configure all collectible keys
   - Ensure Player has `PlayerController` and `PlayerInteract` components

---

## 🎯 How to Play

### Controls
- **WASD** - Move
- **Mouse** - Look around
- **E** - Interact with objects
- **F** - Toggle flashlight
- **ESC** - Pause menu

### Objective
1. **Explore** the haunted environment
2. **Collect** all 3 keys hidden throughout the map
3. **Avoid** the ghost - it attacks when visible
4. **Unlock** the exit door with the code: `371`
5. **Escape** before it's too late!

### Tips
- Listen for audio cues - the ghost whispers before attacking
- Use your flashlight wisely in dark areas
- Keys are often hidden in unexpected places
- The ghost appears and disappears - time your movements carefully

---

## 🧩 Key Scripts Overview

### `PlayerController.cs`
Handles first-person movement, camera rotation, and cursor locking. Uses `CharacterController` for physics-based movement.

### `GhostController.cs`
Manages ghost visibility, fade effects, animations, audio, and particle systems. Includes flicker effects for atmospheric horror.

### `GhostAttack.cs`
Controls ghost attack behavior with distance checking, cooldown system, and player damage mechanics.

### `GameManager.cs`
Singleton pattern managing global game state, player references, inventory tracking, and win/lose conditions.

### `Inventory.cs`
Tracks collected keys, manages inventory state, and integrates with UI for real-time feedback.

### `DoorLock.cs`
Exit door system requiring both key collection (3/3) and code input (371) to unlock.

---

## 🔧 Development Notes

### Setup Scripts Available
The project includes several helper scripts for rapid setup:
- `AutoSetupKeys.cs` - Automatically configures all key objects
- `CompleteGameSetup.cs` - Full game configuration in one click
- `PlayerSetup.cs` - Player prefab and component setup
- `GhostPrefabSetup.cs` - Ghost AI and effects configuration

### Compilation Fixes Applied
All TextMeshPro dependencies have been removed and replaced with Unity's built-in UI Text components. The project compiles without external package dependencies.

### Known Issues
- None currently reported. See Issues tab on GitHub for any open bugs.

---

## 📜 Scenes Breakdown

| Scene | Description |
|-------|-------------|
| `WhisperingShadows.unity` | Main horror game level with full gameplay |
| `Main.unity` | Alternative gameplay level |
| `GAME.unity` | Testing arena |
| `endterm.unity` | End-game scene |
| `SampleScene.unity` | Development sandbox |

---

## 🎨 Asset Credits

This project uses the following assets:
- **Dnk_Dev** - Character models and animations
- **Horror Starter Pack** - Horror-themed props and environment
- **Flooded Grounds** - Atmospheric environment pack
- **JC Stylized Modular Characters** - Character customization system
- **NewPunch** - Animation system

---

## 🤝 Contributing

Contributions are welcome! Please follow these steps:

1. Fork the repository
2. Create a feature branch: `git checkout -b feature/AmazingFeature`
3. Commit your changes: `git commit -m 'Add some AmazingFeature'`
4. Push to the branch: `git push origin feature/AmazingFeature`
5. Open a Pull Request

---

## 📝 License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

---

## 👤 Author

**Arrrzushi**

- GitHub: [@Arrrzushi](https://github.com/Arrrzushi)
- Project: [Whispering Shadows](https://github.com/Arrrzushi/-whispering-shadows)

---

## 🌟 Acknowledgments

- Unity Technologies for the game engine
- Asset creators for their amazing work
- Horror game community for inspiration and feedback

---

## 📞 Support

If you encounter any issues or have questions:
- Open an [Issue](https://github.com/Arrrzushi/-whispering-shadows/issues)
- Check existing documentation in `Assets/SETUP_INSTRUCTIONS.txt`
- Review compilation fixes in `Assets/ALL_SCRIPTS_FIXED.txt`

---

**Built with 💀 in Unity** | *A terrifying journey awaits...*
