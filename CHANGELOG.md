# Changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - 2026-12-28

### Added

- Standalone Unity 6 (`6000.0+`) UPM package distribution under `com.ulyssesalv.lightmap-switcher`.
- Clean `LightingTools.LightmapSwitcher` and `LightingTools.LightmapSwitcher.Editor` namespaces and assembly definitions.
- Dynamic multi-scenario `Lighting Scenarios` Editor window (`Tools > Lightmap Switcher > Lighting Scenarios`) supporting adding, renaming, reordering, and removing any number of scenarios.
- `LightingScenarioCatalog` ScriptableObject asset to store and reload geometry scene, optional target scene, and scenario entries.
- Generalized `MaterialSwapLibrary` and `MaterialSwapUtility` with optional `excludedNamePrefixes` filtering and per-scenario `useAlternateMaterials` toggling, plus prefab-safe Editor restoration (`MaterialSwapEditState`).
- Project-agnostic `LightingDataSceneBinder` defaulting to `Assets` with configurable search folders.
- Runtime async coroutine API (`LoadLightingScenarioRoutine`) with additive lighting scene loading, progress callback, frame-batched material swapping, and light probe retetrahedralization.
- Proper MIT license preserving attribution to the original repository [`laurenth-personal/lightmap-switching-tool`](https://github.com/laurenth-personal/lightmap-switching-tool).
