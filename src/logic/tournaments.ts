// Scheduled knockout tournaments. The schedule is computed from the clock so every client agrees on it
// without a server; leaderboard points live in Firestore when online (simulated rivals when offline).
//
// Each run is a knockout: 8 players, half zombies and half survivors. Only players whose STARTING
// team wins move on (8 → 4 → 2). The winner of the final is the champion. Prizes are paid as soon
// as the run ends.
import type { MatchResult, Profile } from '../types.ts';

export interface TournamentPrize {
  coins: number;
  medals: number;
  skin?: string;
}

export interface Tournament {
  id: string;
  name: string;
  description: string;
  icon: string;
  startsAt: number;
  endsAt: number;
  /** [champion, final loser, semi-final loser, everyone else]. */
  prizes: TournamentPrize[];
}

const HOUR = 3600_000;

function stamp(d: Date): string {
  return `${d.getFullYear()}${String(d.getMonth() + 1).padStart(2, '0')}${String(d.getDate()).padStart(2, '0')}`;
}

function rush(start: Date): Tournament {
  return {
    id: `rush-${stamp(start)}-${String(start.getHours()).padStart(2, '0')}`,
    name: 'Panic Run',
    description: 'A one-hour blitz knockout. You advance only if your team wins.',
    icon: '⚡',
    startsAt: start.getTime(),
    endsAt: start.getTime() + HOUR,
    prizes: [{ coins: 1200, medals: 8 }, { coins: 500, medals: 3 }, { coins: 250, medals: 1 }, { coins: 60, medals: 0 }],
  };
}

function night(start: Date): Tournament {
  return {
    id: `night-${stamp(start)}`,
    name: 'Night Outbreak',
    description: 'Every evening 20:00–22:00. The champion wins the exclusive "Tournament Champion" skin!',
    icon: '🌙',
    startsAt: start.getTime(),
    endsAt: start.getTime() + 2 * HOUR,
    prizes: [{ coins: 2500, medals: 15, skin: 'champion' }, { coins: 1000, medals: 6 }, { coins: 500, medals: 3 }, { coins: 100, medals: 0 }],
  };
}

function cup(start: Date): Tournament {
  return {
    id: `cup-${stamp(start)}`,
    name: 'Apocalypse Cup',
    description: 'The weekend tournament with the biggest prizes, including the exclusive "Tournament Champion" skin!',
    icon: '🏆',
    startsAt: start.getTime(),
    endsAt: start.getTime() + 28 * HOUR,
    prizes: [{ coins: 6000, medals: 40, skin: 'champion' }, { coins: 2500, medals: 15 }, { coins: 1200, medals: 8 }, { coins: 200, medals: 1 }],
  };
}

/** When each kind of tournament runs, in local time. The VR version reads this through `npm run export:vr`. */
export const SCHEDULE = {
  /** One run every `everyHours` hours on the hour (00, 03, 06, ...). */
  rush: { everyHours: 3, from: -2, to: 4 },
  /** Every day at `hour`. */
  night: { hour: 20, from: -1, to: 2 },
  /** Every week on `weekday` (0 = Sunday) at `hour`. */
  cup: { weekday: 5, hour: 18, from: -1, to: 1 },
  listPastHours: 24,
  listAheadHours: 50,
};

/** Tournaments that ended in the last day, are running, or start in the next ~2 days. */
export function getTournaments(now: number): Tournament[] {
  const list: Tournament[] = [];
  const d = new Date(now);
  const { everyHours } = SCHEDULE.rush;
  const r = new Date(d);
  r.setMinutes(0, 0, 0);
  r.setHours(r.getHours() - (r.getHours() % everyHours));
  for (let i = SCHEDULE.rush.from; i <= SCHEDULE.rush.to; i++) list.push(rush(new Date(r.getTime() + i * everyHours * HOUR)));
  for (let i = SCHEDULE.night.from; i <= SCHEDULE.night.to; i++) {
    const n = new Date(d);
    n.setDate(n.getDate() + i);
    n.setHours(SCHEDULE.night.hour, 0, 0, 0);
    list.push(night(n));
  }
  for (let i = SCHEDULE.cup.from; i <= SCHEDULE.cup.to; i++) {
    const c = new Date(d);
    c.setHours(SCHEDULE.cup.hour, 0, 0, 0);
    c.setDate(c.getDate() - ((c.getDay() + 7 - SCHEDULE.cup.weekday) % 7) + i * 7); // back to the cup's weekday
    list.push(cup(c));
  }
  return list
    .filter((t) => t.endsAt > now - SCHEDULE.listPastHours * HOUR && t.startsAt < now + SCHEDULE.listAheadHours * HOUR)
    .sort((a, b) => a.startsAt - b.startsAt);
}

export function getTournamentById(id: string, now: number): Tournament | undefined {
  // Look a week around `now` so recently-ended tournaments can still be claimed.
  for (let off = -7; off <= 2; off++) {
    const found = getTournaments(now + off * 24 * HOUR).find((t) => t.id === id);
    if (found) return found;
  }
  return undefined;
}

export function tournamentStatus(t: Tournament, now: number): 'upcoming' | 'live' | 'ended' {
  if (now < t.startsAt) return 'upcoming';
  if (now <= t.endsAt) return 'live';
  return 'ended';
}

// ---- Start groups -----------------------------------------------------------------------------
// Every tournament is split into 10 equal time slots. Each slot opens for one minute; everyone who
// joins in that minute plays the same knockout run together, then the run starts by itself.

export const TOURNAMENT_GROUPS = 100;
export const GROUP_JOIN_MS = 60_000;

export interface TournamentGroup {
  /** 0-based slot number. */
  index: number;
  startsAt: number;
  /** The minute in which players can still join this group. */
  joinEndsAt: number;
}

export function tournamentGroup(t: Tournament, index: number): TournamentGroup {
  const len = (t.endsAt - t.startsAt) / TOURNAMENT_GROUPS;
  const startsAt = t.startsAt + index * len;
  return { index, startsAt, joinEndsAt: startsAt + Math.min(GROUP_JOIN_MS, len) };
}

/** The group that is open for joining right now, or null. */
export function openGroup(t: Tournament, now: number): TournamentGroup | null {
  if (now < t.startsAt || now >= t.endsAt) return null;
  const len = (t.endsAt - t.startsAt) / TOURNAMENT_GROUPS;
  const g = tournamentGroup(t, Math.min(TOURNAMENT_GROUPS - 1, Math.floor((now - t.startsAt) / len)));
  return now < g.joinEndsAt ? g : null;
}

/** The next group that will open, or null when the tournament has no more groups. */
export function nextGroup(t: Tournament, now: number): TournamentGroup | null {
  for (let i = 0; i < TOURNAMENT_GROUPS; i++) {
    const g = tournamentGroup(t, i);
    if (g.startsAt > now) return g;
  }
  return null;
}

/** Bonus leaderboard points for winning a whole knockout run. */
export const CHAMPION_POINTS = 300;

export const MATCH_POINTS = { win: 100, task: 10, infection: 15, survivedSecondsPerPoint: 10 };

export function tournamentPoints(r: MatchResult): number {
  const champion = knockoutOutcome(r)?.kind === 'champion' ? CHAMPION_POINTS : 0;
  return (r.won ? MATCH_POINTS.win : 0) + r.tasks * MATCH_POINTS.task + r.infections * MATCH_POINTS.infection + Math.floor(r.secondsSurvived / MATCH_POINTS.survivedSecondsPerPoint) + champion;
}

// ---- Knockout -------------------------------------------------------------------------------

export type KnockoutOutcome =
  | { kind: 'advance'; nextSize: number }
  | { kind: 'champion' }
  /** 2 = lost the final, 3 = lost the semi-final, 4 = out earlier. */
  | { kind: 'out'; place: 2 | 3 | 4 };

/** What a knockout round result means for the local player. */
export function knockoutOutcome(r: MatchResult): KnockoutOutcome | null {
  if (r.mode !== 'tournament') return null;
  const size = r.roundSize ?? 2;
  if (r.won) {
    const next = r.advancing ?? 1;
    return next <= 1 ? { kind: 'champion' } : { kind: 'advance', nextSize: next };
  }
  return { kind: 'out', place: size <= 2 ? 2 : size <= 4 ? 3 : 4 };
}

/** Name of the round played with `size` players. */
export function roundName(size: number): string {
  if (size <= 2) return 'Final';
  if (size <= 4) return 'Semi-final';
  if (size <= 8) return 'Quarter-final';
  return 'Opening round';
}

/** The prize for finishing a run, or null while the run is still going. */
export function knockoutPrize(t: Tournament, o: KnockoutOutcome): TournamentPrize | null {
  if (o.kind === 'advance') return null;
  if (o.kind === 'champion') return t.prizes[0];
  return t.prizes[o.place - 1] ?? t.prizes[t.prizes.length - 1];
}

export const PRIZE_LABELS = ['Champion', 'Final', 'Semi-final', 'Participation'];

export interface LeaderboardEntry {
  uid: string;
  name: string;
  points: number;
  isBot?: boolean;
}

function seeded(seed: number) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

export const RIVALS = ['ZombieKing', 'NightNinja', 'Survivor99', 'DrDeath', 'BrainEater', 'TheShadow', 'Rex_IL', 'ZombieQueen', 'Speedy', 'SuperHero'];

/** Offline-mode rivals whose scores grow over the tournament window. */
export function simulatedRivals(t: Tournament, now: number): LeaderboardEntry[] {
  let h = 0;
  for (const ch of t.id) h = (h * 31 + ch.charCodeAt(0)) >>> 0;
  const rng = seeded(h);
  const frac = Math.max(0, Math.min(1, (now - t.startsAt) / (t.endsAt - t.startsAt)));
  const scale = (t.endsAt - t.startsAt) / HOUR;
  return RIVALS.slice(0, 7).map((name, i) => ({
    uid: `rival-${i}`,
    name,
    points: Math.round(rng() * 900 * Math.sqrt(scale) * frac),
    isBot: true,
  }));
}

export function rankOf(entries: LeaderboardEntry[], uid: string): number {
  const sorted = [...entries].sort((a, b) => b.points - a.points);
  return sorted.findIndex((e) => e.uid === uid) + 1;
}

export function registerForTournament(p: Profile, t: Tournament): Profile {
  if (p.tournaments[t.id]) return p;
  return { ...p, tournaments: { ...p.tournaments, [t.id]: { tournamentId: t.id, points: 0, claimed: false, endsAt: t.endsAt } } };
}

