# Lightmap Switcher for Unity

A standalone Unity 6 UPM package for switching **pre-baked lightmaps**, **skyboxes**, **additive lighting scenes**, and **optional material overrides** on a static geometry scene at runtime and in the Unity Editor.

## Original Project & Credits

This package is a modernized, project-agnostic fork/repackaging based on the original **Lightmap Switching Tool** by **Laurent Harduin**:

- Original repository: [https://github.com/laurenth-personal/lightmap-switching-tool](https://github.com/laurenth-personal/lightmap-switching-tool)
- Original license: MIT License (`Copyright (c) 2018 Laurent Harduin`)

See [LICENSE.md](LICENSE.md) for the full license text.

## Features

- **Runtime lightmap & skybox switching**: Apply baked color, directional, and shadowmask textures, lightmap mode, renderer/terrain lightmap indices and scale/offset, and skybox per scenario.
- **Additive lighting scene loading**: Optionally load each scenario's lighting scene additively (for realtime/mixed lights and reflection probes), set it active, unload the previous lighting scene, and retetrahedralize light probes.
- **Async loading with progress callback**: Use `LoadLightingScenarioRoutine` for coroutine-driven transitions with scene load progress reporting.
- **Dynamic Lighting Scenarios window**: Manage any number of named scenarios (`Tools > Lightmap Switcher > Lighting Scenarios`)—add, rename, reorder, remove, open, bake, recover, link, and preview scenarios.
- **Catalog workflow**: Save and reload scenario configurations using a `LightingScenarioCatalog` asset.
- **Optional material swapping**: Swap pairs of default and alternate materials per scenario via `MaterialSwapLibrary`, with frame-batched runtime application, configurable GameObject name-prefix exclusions, and prefab-safe Editor restoration on save.
- **Automatic `LightingDataAsset` scene binding**: `LightingDataSceneBinder` resolves and repairs missing `m_Scene` references across your project's `Assets` folder (or custom folders).
- **Dynamic Editor restoration**: `LightingScenarioDynamicRestore` preserves lightmap bindings on non-GI-contributing objects when properties change in the Editor.

## Requirements

- **Unity 6 (`6000.0`) or newer**
- Auto-baking disabled in your geometry and lighting scenes

## Installation (Git URL)

### Option 1: Unity Package Manager UI

1. Open **Window > Package Manager**.
2. Click **+** (top-left) and select **Add package from git URL...**.
3. Enter:
   ```text
   https://github.com/Ulysses-Alv/unity-lightmap-switcher.git
   ```
   Or pin a specific release tag:
   ```text
   https://github.com/Ulysses-Alv/unity-lightmap-switcher.git#v1.0.0
   ```

### Option 2: `Packages/manifest.json`

Add the dependency manually:

```json
{
  "dependencies": {
    "com.ulyssesalv.lightmap-switcher": "https://github.com/Ulysses-Alv/unity-lightmap-switcher.git#v1.0.0"
  }
}
```

## Quick Start

### 1. Prepare Scenes

- Create a **Geometry Scene** containing your static geometry (with Auto Generate lighting disabled).
- Create one or more **Lighting Scenes** containing lights, skyboxes, and reflection probes (without duplicating static geometry, and with Auto Generate disabled).
- Ensure your scenes are added to **Build Profiles / Build Settings** if you enable additive lighting scene loading (`Link Scene` / `Link All Scenes` adds lighting scenes automatically).

### 2. Configure & Bake Scenarios

1. Open **Tools > Lightmap Switcher > Lighting Scenarios**.
2. Assign your **Geometry Scene** (and optionally a **Target Scene** if your `LevelLightmapData` component lives in a separate scene).
3. Click **+ Add Scenario** to add entries, give each a name, and assign its **Lighting Scene**.
4. Click **Bake & Save** on each scenario (or **Bake All Scenarios**). Assets are created automatically under `<GeometrySceneFolder>/LightingScenarios/`.
5. Click **Setup LevelLightmapData** to add/update the `LevelLightmapData` component with your scenarios in the listed order.
6. Optionally click **Preview** to test scenarios right in the Editor.

### 3. Optional: Use a Catalog Asset

1. Right-click in the Project window and choose **Create > Lighting > Lighting Scenario Catalog**.
2. Select the catalog and click **Open Lighting Scenarios** (or assign it in the window's **Catalog** field).
3. Use **Save to Catalog** to persist changes to your geometry scene, target scene, and scenario list.

### 4. Switch Scenarios at Runtime

```csharp
using System.Collections;
using LightingTools.LightmapSwitcher;
using UnityEngine;

public class LightingController : MonoBehaviour
{
    [SerializeField] private LevelLightmapData lightmapData;

    public void SwitchByIndex(int index)
    {
        lightmapData.LoadLightingScenario(index);
    }

    public void SwitchByName(string scenarioName)
    {
        lightmapData.LoadLightingScenario(scenarioName);
    }

    public IEnumerator SwitchAsync(int index)
    {
        yield return lightmapData.LoadLightingScenarioRoutine(index, progress =>
        {
            Debug.Log($"Lighting load progress: {progress:P0}");
        });
    }
}
```

## Optional Material Swapping

Use `MaterialSwapLibrary` to automatically swap materials (for example, lit vs. unlit windows or day vs. night architecture materials) when baking or switching scenarios:

1. Create a library via **Create > Lighting > Material Swap Library**.
2. Populate **Pairs** with `defaultMaterial` and `alternateMaterial` references.
3. Optionally add **Excluded Name Prefixes** to skip specific GameObjects and their descendants.
4. Assign the library to the **Material Swap Library** field on your `LevelLightmapData` component.
5. On each `LightingScenarioData` asset that should use the alternate variants, enable **Use Alternate Materials**.

During runtime coroutine switches, materials are applied in batches (`MaterialSwapUtility.ApplyBatchSize = 32`) across frames to minimize hitches. In the Editor, prefab instance overrides are captured before previewing/baking and automatically restored when saving the scene.

## Static Batching

If your scenarios use different lightmap resolutions or atlas packing:

- Keep **Apply Lightmap Scale And Offset** enabled on `LevelLightmapData`.
- Disable **Static Batching** in Player Settings.

If all scenarios share identical lightmap resolutions and atlas packing, you can disable **Apply Lightmap Scale And Offset** and keep static batching enabled.

## License

This package is licensed under the [MIT License](LICENSE.md).
Based on [laurenth-personal/lightmap-switching-tool](https://github.com/laurenth-personal/lightmap-switching-tool) by Laurent Harduin (MIT License).
