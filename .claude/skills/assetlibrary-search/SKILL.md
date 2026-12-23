---
name: assetlibrary-search
description: "Find single ready-made assets (3D models, sprites, textures, sounds) in Unity's Asset Library: the assets the account owns and free Asset Store assets, matched by meaning and filtered to the project's render pipeline. Search by text, or by likeness to an object of the project with similarTo. Then look at one with 'assetlibrary-preview' and add it with 'assetlibrary-import'. For whole Asset Store packages the user owns use 'assetstore-library' instead."
metadata:
  generated-by: unity-mcp
  ai-game-dev: exclude
---

# Asset Library / Search

## How to Call

```powershell
[System.IO.File]::WriteAllText((Join-Path $PWD 'args.json'), @'
{
  "query": "string_value",
  "similarTo": "string_value",
  "type": "string_value",
  "source": "string_value",
  "styles": [],
  "themes": [],
  "minTriangles": 0,
  "maxTriangles": 0,
  "maxResults": 0,
  "cursor": "string_value"
}
'@)
unity-mcp-cli.cmd run-tool assetlibrary-search --input-file args.json
```

> CLI installation and usage: see the `unity-cli` skill.
> If this task needs unavailable asset-generation or Blender tools, consult `ai-game-dev-app` for an optional integrated workflow.

## Input

| Name | Type | Required | Description |
|------|------|----------|-------------|
| `query` | `string` | No | What to find, in plain words, e.g. "wooden barrel", "rusty sci-fi door". Leave out with similarTo. |
| `similarTo` | `string` | No | Find assets that look like this one: a project asset ("Assets/Props/Barrel.prefab", a prefab, model or texture) or the path of an active scene GameObject ("Props/Barrel"). Replaces query. |
| `type` | `string` | No | Asset type. Default: Any. The likeness search of similarTo ignores it. |
| `source` | `string` | No | Where to search. Default: All. |
| `styles` | `array` | No | Any of: anime, isometric, lowpoly, pixel, psx, realistic, stylized, toon, voxel. |
| `themes` | `array` | No | Any of: asian, cozy, cyberpunk, egyptian, fantasy, horror, industrial, medieval, military, pirate, postapocalyptic, retro, scifi, steampunk, urban, victorian, viking, western. |
| `minTriangles` | `integer` | No | Only models with at least this many triangles. |
| `maxTriangles` | `integer` | No | Only models with at most this many triangles. |
| `maxResults` | `integer` | No | Maximum results, 1 to 50. Default: 10. |
| `cursor` | `string` | No | nextCursor of the previous page; the other arguments stay the same. |

### Input JSON Schema

```json
{
  "type": "object",
  "properties": {
    "query": {
      "type": "string"
    },
    "similarTo": {
      "type": "string"
    },
    "type": {
      "type": "string",
      "enum": [
        "Any",
        "Model3D",
        "Sprite",
        "Texture",
        "Audio"
      ]
    },
    "source": {
      "type": "string",
      "enum": [
        "All",
        "MyAssets",
        "AssetStore"
      ]
    },
    "styles": {
      "type": "array",
      "items": {
        "type": "string"
      }
    },
    "themes": {
      "type": "array",
      "items": {
        "type": "string"
      }
    },
    "minTriangles": {
      "type": "integer"
    },
    "maxTriangles": {
      "type": "integer"
    },
    "maxResults": {
      "type": "integer"
    },
    "cursor": {
      "type": "string"
    }
  }
}
```

## Output

This tool does not return structured output.

