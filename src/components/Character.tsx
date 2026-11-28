// Draws a player from a Skin: round body, pattern, hair, face, accessory and outfit.
// Zombies get a sickly green tint, stitches, dull hair and glowing eyes.
import { Glyph } from './Icon';
import React from 'react';
import { StyleSheet, View } from 'react-native';
import { Text } from '../i18n/Text';
import type { Role, Skin } from '../types';

interface Props {
  skin: Skin;
  size: number;
  role?: Role;
  outfit?: string | null;
  facing?: number; // radians, eyes look this way
  shielded?: boolean;
  ghosted?: boolean;
  emblem?: boolean; // the game's symbol: always the original clean drawing, without dirt, hair or face details
}

function mix(hex: string, other: string, t: number): string {
  const a = parseInt(hex.slice(1), 16);
  const b = parseInt(other.slice(1), 16);
  const ch = (shift: number) => Math.round(((a >> shift) & 255) * (1 - t) + ((b >> shift) & 255) * t);
  return `#${((ch(16) << 16) | (ch(8) << 8) | ch(0)).toString(16).padStart(6, '0')}`;
}

// Everyone is dirty (the VR characters are too): [left, top, width, height, color], in shares of the size.
const GRIME: [number, number, number, number, string][] = [
  [0.04, 0.52, 0.3, 0.22, 'rgba(74, 50, 26, 0.55)'],
  [0.6, 0.66, 0.34, 0.26, 'rgba(74, 50, 26, 0.6)'],
  [0.32, 0.8, 0.28, 0.18, 'rgba(24, 18, 14, 0.45)'],
  [0.62, 0.06, 0.24, 0.16, 'rgba(24, 18, 14, 0.4)'],
  [0.1, 0.14, 0.16, 0.2, 'rgba(74, 50, 26, 0.45)'],
  [0.42, 0.58, 0.07, 0.07, 'rgba(24, 18, 14, 0.55)'],
  [0.76, 0.46, 0.08, 0.06, 'rgba(74, 50, 26, 0.65)'],
  [0.2, 0.76, 0.06, 0.08, 'rgba(24, 18, 14, 0.5)'],
];
// Zombies also carry blood.
const BLOOD: [number, number, number, number, string][] = [
  [0.18, 0.64, 0.2, 0.24, 'rgba(110, 12, 8, 0.8)'],
  [0.66, 0.2, 0.14, 0.12, 'rgba(110, 12, 8, 0.7)'],
];

// The hair color goes with the skin (the same rule is in the VR version, CharacterView.cs).
const HAIR_COLORS = ['#241710', '#4a2e1a', '#8a6a3a', '#5c2414', '#151414'];
const hairColor = (id: string) => HAIR_COLORS[[...id].reduce((sum, c) => sum + c.charCodeAt(0), 0) % HAIR_COLORS.length];
// Locks hanging over the forehead: [left, top, width, height, turn in degrees].
const LOCKS: [number, number, number, number, number][] = [
  [0.06, 0.1, 0.12, 0.27, 24],
  [0.17, 0.08, 0.14, 0.2, 38],
  [0.29, 0.07, 0.13, 0.18, 44],
  [0.43, 0.06, 0.13, 0.17, 50],
  [0.58, 0.07, 0.12, 0.17, -32],
  [0.71, 0.09, 0.13, 0.2, -30],
  [0.83, 0.12, 0.11, 0.26, -18],
];

function CharacterImpl({ skin, size, role = 'survivor', outfit, facing = 0, shielded, ghosted, emblem }: Props) {
  const zombie = role === 'zombie';
  const body = zombie ? mix(skin.body, '#6b8f3a', 0.55) : skin.body;
  const accent = zombie ? mix(skin.accent, '#2d3b16', 0.5) : skin.accent;
  const r = size / 2;
  const lookX = Math.cos(facing) * size * 0.06;
  const lookY = Math.sin(facing) * size * 0.06;
  const eyeSize = size * 0.2;
  const eyeColor = zombie ? '#d4ff3a' : '#ffffff';
  const pupil = zombie ? '#ff2a2a' : '#111';
  const iris = zombie || emblem ? 'transparent' : '#7a5220';
  const hair = zombie ? mix(hairColor(skin.id), '#4c5046', 0.55) : hairColor(skin.id);
  const strand = mix(hair, '#ffffff', 0.16);

  const eye = (left: number) => {
    const style = { left, top: size * 0.3, width: eyeSize, height: skin.eyes === 'sleepy' ? eyeSize * 0.55 : eyeSize };
    return (
      <View key={left} style={[styles.eye, style, { backgroundColor: eyeColor, borderRadius: eyeSize / 2 }]}>
        <View style={[styles.iris, { width: eyeSize * 0.64, height: eyeSize * 0.64, borderRadius: eyeSize, backgroundColor: iris, transform: [{ translateX: lookX }, { translateY: lookY }] }]}>
          <View style={{ width: eyeSize * (emblem ? 0.45 : 0.38), height: eyeSize * (emblem ? 0.45 : 0.38), borderRadius: eyeSize, backgroundColor: pupil }} />
          {zombie || emblem ? null : <View style={[styles.abs, { left: eyeSize * 0.14, top: eyeSize * 0.1, width: eyeSize * 0.16, height: eyeSize * 0.16, borderRadius: eyeSize, backgroundColor: '#fff' }]} />}
        </View>
        {emblem ? null : <View style={[styles.abs, { top: -size * 0.012, left: -size * 0.008, right: -size * 0.008, height: size * 0.03, borderRadius: size, backgroundColor: 'rgba(30, 16, 12, 0.8)' }]} />}
        {skin.eyes === 'angry' ? (
          <View style={[styles.brow, { width: eyeSize * 1.1, height: size * 0.05, top: -size * 0.04, backgroundColor: accent, transform: [{ rotate: left < r ? '20deg' : '-20deg' }] }]} />
        ) : null}
      </View>
    );
  };

  return (
    <View style={{ width: size, height: size, opacity: ghosted ? 0.35 : 1 }}>
      {shielded ? <View style={[styles.shield, { width: size * 1.45, height: size * 1.45, borderRadius: size, left: -size * 0.225, top: -size * 0.225 }]} /> : null}
      <View style={[styles.body, { width: size, height: size, borderRadius: r, backgroundColor: body, borderColor: accent, borderWidth: Math.max(1.5, size * 0.07) }]}>
        {skin.pattern === 'stripes' ? (
          <>
            <View style={[styles.abs, { top: size * 0.62, height: size * 0.1, left: 0, right: 0, backgroundColor: accent }]} />
            <View style={[styles.abs, { top: size * 0.8, height: size * 0.1, left: 0, right: 0, backgroundColor: accent }]} />
          </>
        ) : null}
        {skin.pattern === 'spots' ? (
          <>
            <View style={[styles.abs, { top: size * 0.62, left: size * 0.18, width: size * 0.16, height: size * 0.16, borderRadius: size, backgroundColor: accent }]} />
            <View style={[styles.abs, { top: size * 0.7, left: size * 0.58, width: size * 0.12, height: size * 0.12, borderRadius: size, backgroundColor: accent }]} />
            <View style={[styles.abs, { top: size * 0.12, left: size * 0.66, width: size * 0.1, height: size * 0.1, borderRadius: size, backgroundColor: accent }]} />
          </>
        ) : null}
        {skin.pattern === 'split' ? <View style={[styles.abs, { top: 0, bottom: 0, left: size * 0.46, width: size * 0.54, backgroundColor: accent, opacity: 0.55 }]} /> : null}
        {skin.pattern === 'ring' ? (
          <View style={[styles.abs, { top: size * 0.1, left: size * 0.1, right: size * 0.1, bottom: size * 0.1, borderRadius: size, borderWidth: size * 0.05, borderColor: accent, opacity: 0.7 }]} />
        ) : null}
        {emblem ? null : (
          <>
            <View style={[styles.abs, { left: -size * 0.08, top: -size * 0.16, width: size * 1.16, height: size * 0.34, borderBottomLeftRadius: size * 0.2, borderBottomRightRadius: size * 0.42, backgroundColor: hair }]} />
            {LOCKS.map(([left, top, width, height, turn], i) => (
              <View key={i} style={[styles.abs, { left: size * left, top: size * top, width: size * width, height: size * height, borderRadius: size, backgroundColor: hair, transform: [{ rotate: `${turn}deg` }] }]} />
            ))}
            {[0.16, 0.34, 0.52, 0.72].map((left, i) => (
              <View key={left} style={[styles.abs, { left: size * left, top: size * (0.07 + 0.015 * (i % 2)), width: size * 0.17, height: Math.max(0.8, size * 0.022), borderRadius: size, backgroundColor: strand, transform: [{ rotate: '-24deg' }] }]} />
            ))}
            <View style={[styles.abs, { top: size * 0.52, left: size * 0.46, width: size * 0.08, height: size * 0.05, borderRadius: size, backgroundColor: 'rgba(40, 15, 8, 0.3)' }]} />
            {zombie ? null : <View style={[styles.abs, { top: size * 0.64, left: size * 0.39, width: size * 0.22, height: size * 0.055, borderRadius: size, backgroundColor: 'rgba(94, 28, 28, 0.85)' }]} />}
            {(zombie ? [...GRIME, ...BLOOD] : GRIME).map(([left, top, width, height, color], i) => (
              <View key={i} style={[styles.abs, { left: size * left, top: size * top, width: size * width, height: size * height, borderRadius: size, backgroundColor: color, transform: [{ rotate: `${i * 37}deg` }] }]} />
            ))}
          </>
        )}
        {zombie ? (
          <View style={[styles.abs, { top: size * 0.62, left: size * 0.28, width: size * 0.44, height: size * 0.06, backgroundColor: '#3a1010' }]}>
            {[0, 1, 2, 3].map((i) => (
              <View key={i} style={{ position: 'absolute', left: (i * size * 0.44) / 4 + size * 0.03, top: -size * 0.04, width: size * 0.03, height: size * 0.14, backgroundColor: '#3a1010' }} />
            ))}
          </View>
        ) : null}
      </View>
      {skin.eyes === 'cyclops' ? (
        <View style={[styles.eye, { left: r - eyeSize * 0.7, top: size * 0.26, width: eyeSize * 1.4, height: eyeSize * 1.4, borderRadius: eyeSize, backgroundColor: eyeColor }]}>
          <View style={{ width: eyeSize * 0.6, height: eyeSize * 0.6, borderRadius: eyeSize, backgroundColor: pupil, transform: [{ translateX: lookX }, { translateY: lookY }] }} />
        </View>
      ) : (
        [eye(size * 0.2), eye(size * 0.6)]
      )}
      {skin.accessory ? <View style={[styles.emoji, { left: size * 0.55, top: -size * 0.22 }]}><Glyph emoji={skin.accessory} size={size * 0.42} color="#ffd23f" /></View> : null}
      {outfit ? <View style={[styles.emoji, { left: size * 0.22, top: -size * 0.42 }]}><Glyph emoji={outfit} size={size * 0.5} color="#ffd23f" /></View> : null}
    </View>
  );
}

export const Character = React.memo(CharacterImpl);

const styles = StyleSheet.create({
  body: { overflow: 'hidden', position: 'absolute', left: 0, top: 0 },
  abs: { position: 'absolute' },
  iris: { alignItems: 'center', justifyContent: 'center' },
  eye: { position: 'absolute', alignItems: 'center', justifyContent: 'center', overflow: 'visible' },
  brow: { position: 'absolute' },
  emoji: { position: 'absolute', textAlign: 'center' },
  shield: { position: 'absolute', borderWidth: 3, borderColor: 'rgba(111, 200, 255, 0.9)', backgroundColor: 'rgba(111, 200, 255, 0.15)' },
});
