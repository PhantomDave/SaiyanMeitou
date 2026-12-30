// Paints skin over the eyebrows of Saiyan Race's heads while a character is a Super Saiyan 3. No texture is changed.
// meitouCharacterValue: rgb is the skin next to the brows (SaiyanFace.cs), w is 0 for nothing to do, 1 for a man, 2 for a woman.
float browDistance(vec2 p, vec2 a, vec2 b)
{
    vec2 d = b - a;
    return length(p - a - d * clamp(dot(p - a, d) / dot(d, d), 0.0, 1.0));
}

void hookSurface(inout vec3 albedo, inout float gloss, inout float metal, inout float alpha, vec2 uv, vec4 meshColour, vec3 bind)
{
    // the head texture lies at v from -1 to 0
    if (meitouCharacterValue.w < 0.5 || uv.y >= 0.0) return;

    // both brows are one line of three points, mirrored around the nose
    bool woman = meitouCharacterValue.w > 1.5;
    vec2 p = vec2(abs(uv.x - 0.5075), uv.y + 1.0);
    vec2 inner = woman ? vec2(0.030, 0.545) : vec2(0.027, 0.4835);
    vec2 middle = woman ? vec2(0.075, 0.527) : vec2(0.085, 0.467);
    vec2 outer = woman ? vec2(0.140, 0.5285) : vec2(0.165, 0.4775);
    float radius = woman ? 0.0115 : 0.0165;
    float soft = woman ? 0.008 : 0.010;

    float near = 1.0 - smoothstep(radius, radius + soft, min(browDistance(p, inner, middle), browDistance(p, middle, outer)));
    float darker = dot(meitouCharacterValue.rgb - albedo, vec3(0.3, 0.59, 0.11)); // hair is darker than the skin around it
    albedo = mix(albedo, meitouCharacterValue.rgb, near * smoothstep(0.0, 0.1, darker));
}
