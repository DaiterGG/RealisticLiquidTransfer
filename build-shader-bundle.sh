#!/usr/bin/env bash
set -euo pipefail

repository_root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
unity_project="$repository_root/unity-shader-project"
source_audio="$repository_root/resources/audio"
unity_audio="$unity_project/Assets/Audio"
bundle="$unity_project/AssetBundles/liquidshaders.bundle"
packaged_bundle="$repository_root/resources/liquidshaders.bundle"
build_log="$repository_root/obj/unity-shader-build.log"
unity_editor="${UNITY_EDITOR:-}"

if [[ -z "$unity_editor" ]]; then
  for candidate in \
    "$HOME/Unity/Hub/Editor/2022.3.62f3/Editor/Unity" \
    "/opt/unity/Editor/Unity"; do
    if [[ -x "$candidate" ]]; then
      unity_editor="$candidate"
      break
    fi
  done
fi

if [[ -z "$unity_editor" || ! -x "$unity_editor" ]]; then
  printf 'Unity 2022.3.62f3 Editor not found. Set UNITY_EDITOR to its executable path.\n' >&2
  exit 1
fi

if [[ ! -d "$source_audio" ]]; then
  printf 'Audio source directory not found: %s\n' "$source_audio" >&2
  exit 1
fi

project_version="$(sed -n 's/^m_EditorVersion: //p' "$unity_project/ProjectSettings/ProjectVersion.txt")"
if [[ "$project_version" != "2022.3.62f3" ]]; then
  printf 'Expected Unity 2022.3.62f3 project, found: %s\n' "${project_version:-unknown}" >&2
  exit 1
fi

mkdir -p "$unity_audio" "$(dirname "$build_log")"
cp -a "$source_audio/." "$unity_audio/"

if ! "$unity_editor" \
  -batchmode \
  -nographics \
  -quit \
  -projectPath "$unity_project" \
  -buildTarget StandaloneWindows64 \
  -executeMethod RealisticLiquidTransfer.Editor.BuildLiquidShaderBundle.Build \
  -logFile "$build_log"; then
  printf 'Unity shader bundle build failed. See %s\n' "$build_log" >&2
  exit 1
fi

if grep -Fq "Shader error in 'RealisticLiquidTransfer/LiquidSurface'" "$build_log"; then
  printf 'Unity reported liquid shader compilation errors. See %s\n' "$build_log" >&2
  exit 1
fi

if ! grep -Fq "Built URP liquid shader and container impact audio bundle with Unity 2022.3.62f3:" "$build_log"; then
  printf 'Unity did not confirm a successful shader bundle build. See %s\n' "$build_log" >&2
  exit 1
fi

if [[ ! -f "$bundle" ]]; then
  printf 'Unity did not produce the shader bundle: %s\n' "$bundle" >&2
  exit 1
fi

cp -f "$bundle" "$packaged_bundle"
printf 'Built and packaged shader bundle: %s\n' "$packaged_bundle"
