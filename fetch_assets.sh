#!/usr/bin/env bash
set -e
mkdir -p Assets/StreamingAssets/Models

echo "Downloading real smooth rigged 3D .glb assets into Assets/StreamingAssets/Models/..."
curl -fL "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Soldier.glb"  -o Assets/StreamingAssets/Models/player_character.glb
curl -fL "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Michelle.glb" -o Assets/StreamingAssets/Models/pedestrian.glb
curl -fL "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Xbot.glb"     -o Assets/StreamingAssets/Models/cyber_npc.glb
curl -fL "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/ferrari.glb"  -o Assets/StreamingAssets/Models/sports_coupe.glb

echo "Done! All real 3D .glb assets are ready to push or build."
