#ifndef WILDBRUSH_HOLES_INCLUDED
#define WILDBRUSH_HOLES_INCLUDED

// The holes that caves leave in the land. The land is a height map and cannot have one, so the ground is
// simply not drawn inside up to 8 boxes, each turned as its cave is. Set by Adventure/Play/Caves (CaveHole);
// with none set the count is 0 and the ground is whole.
float4 _HoleBoxes[8]; // xy = middle (world x, z), z = half the width, w = half the length
float4 _HoleTurns[8]; // x = cos, y = sin of the cave's yaw
float _HoleCount;

// Leave out what lies in a hole: call first in the fragment of anything that lies on the land.
void CutHoles(float3 world)
{
    for (int k = 0; k < (int)_HoleCount; k++)
    {
        float2 d = world.xz - _HoleBoxes[k].xy;
        float2 turn = _HoleTurns[k].xy;
        float2 own = float2(d.x * turn.x - d.y * turn.y, d.x * turn.y + d.y * turn.x);
        clip(max(abs(own.x) - _HoleBoxes[k].z, abs(own.y) - _HoleBoxes[k].w));
    }
}

#endif
