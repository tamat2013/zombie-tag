// The rules of an online room that need no server, shared by the regular game and (exported) the VR version.
import { KNOCKOUT_SIZE } from '../engine/constants.ts';
import type { Room } from '../services/roomService';

/** Most players a classic room can hold. */
export const MAX_ROOM_PLAYERS = 10;

/** Open rooms older than this are treated as abandoned. */
export const PUBLIC_ROOM_MAX_AGE_MS = 20 * 60 * 1000;

/** A room code: this many of these letters (no I or O, they read like 1 and 0). */
export const ROOM_CODE_LETTERS = 'ABCDEFGHJKLMNPQRSTUVWXYZ';
export const ROOM_CODE_LENGTH = 5;

/** The most waiting rooms the room list shows. */
export const ROOM_LIST_LIMIT = 60;

export const ROOM_ERRORS = {
  create: 'Could not create a room, try again',
  notFound: 'Room not found',
  started: 'The match in this room has already started',
  closed: 'Joining this tournament group has closed',
  underway: 'The tournament in this room is already underway',
  full: 'The room is full',
};

/** Most players a room can hold (a knockout tournament always starts with 8). */
export function roomCapacity(room: Pick<Room, 'mode'>): number {
  return room.mode === 'tournament' ? KNOCKOUT_SIZE : MAX_ROOM_PLAYERS;
}

/** True when the knockout already started and `uid` was knocked out. */
export function knockedOut(room: Room, uid: string): boolean {
  return !!room.knockout?.alive?.length && !room.knockout.alive.includes(uid);
}

/** True for an open room that can still take players and has not been left behind. */
export function isJoinableOpenRoom(r: Room, now: number): boolean {
  const created = typeof r.createdAt === 'number' ? r.createdAt : now;
  if (r.joinUntil && now >= r.joinUntil) return false;
  return !!r.public && r.status === 'lobby' && now - created < PUBLIC_ROOM_MAX_AGE_MS && Object.keys(r.players ?? {}).length < roomCapacity(r);
}
