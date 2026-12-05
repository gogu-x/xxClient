#ifndef XIUXIAN_COMBATANT_PALETTE
#define XIUXIAN_COMBATANT_PALETTE

// 0 keeps the source palette (hair, weapons), 1 is the hero's robe, 2 is Maw.
inline half3 CombatantAlbedo(half3 color, half palette)
{
    if (palette < .5h) return color;
    if (palette > 1.5h) return saturate(color * half3(1.18h, 1.08h, 1.19h) + half3(.020h, .013h, .027h));
    half redCloth = smoothstep(.29h, .54h, (color.r - max(color.g, color.b)) / max(.04h, color.r));
    half weave = saturate(1.15h * color.r + .095h);
    return lerp(color, weave * half3(.12h, .81h, .67h), redCloth);
}

inline half3 MawGlow(half3 markings)
{
    half strength = max(markings.r, max(markings.g, markings.b));
    return half3(1.0h, .45h, .095h) * smoothstep(.055h, .85h, strength) * .83h;
}

#endif
