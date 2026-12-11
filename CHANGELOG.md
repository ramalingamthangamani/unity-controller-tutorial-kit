# Changelog

## [1.0.0] - 2026-12-11
- Extracted `ControllerTutorialKit` into a standalone Unity Package Manager (`com.ram.controller-tutorial-kit`) package.
- Zero-dependency `Runtime/` assembly with `ControllerTutorial`, `ControllerTutorialSession`, `ControllerTutorialProfile`, `ControllerTutorialLesson`, and seam interfaces.
- Optional `Adapters/Meta`, `Adapters/MetaInteraction`, and `Adapters/UGUI` assemblies gated by `versionDefines` (`com.meta.xr.sdk.core`, `com.meta.xr.sdk.interaction`, `com.unity.ugui`).
- Editor tools for profile creation, status reporting, card authoring, and `.unitypackage` export.
