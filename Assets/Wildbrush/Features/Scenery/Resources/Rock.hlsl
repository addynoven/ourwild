#ifndef WILDBRUSH_ROCK
#define WILDBRUSH_ROCK

// The cliffs and rocks' file.

// A cliff's face in Ground.shader: c is the painted rock, n the smooth normal, steep how much of it is wall.
float3 RockFace(float3 c, float3 w, float3 n, float steep) { return c; }

// A loose stone in Solid.shader, before its light: c is its colour.
float3 RockStone(float3 c, float3 w, float3 n) { return c; }

#endif
