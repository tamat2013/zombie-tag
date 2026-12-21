#!/usr/bin/env node
// F5 test runs for the VR version (used by .vscode/launch.json).
//   node scripts/vr-run.js play    Open Unity (or reuse the open editor) and press Play on the Menu scene.
//                                  A Quest 3 on Link / Air Link shows it in the headset; otherwise desktop test mode.
//   node scripts/vr-run.js play obstacle_saw   The same, but straight into that obstacle course.
//   node scripts/vr-run.js quest   Build the Quest APK, install it on a Quest connected by USB and start it.
const { spawn, spawnSync } = require('node:child_process');
const fs = require('node:fs');
const path = require('node:path');

const ROOT = path.resolve(__dirname, '..');
const PROJECT = path.join(ROOT, 'zombie tag horror', 'Zombietag-VR');
const APP_ID = 'com.zombieoutbreak.game.vr';
const EDITOR_VERSION = fs.readFileSync(path.join(PROJECT, 'ProjectSettings', 'ProjectVersion.txt'), 'utf8').match(/m_EditorVersion:\s*(\S+)/)[1];
const REQUEST = path.join(PROJECT, 'Temp', 'zt-request.txt');
const RESULT = path.join(PROJECT, 'Builds', 'last-build.txt');
const APK = path.join(PROJECT, 'Builds', 'ZombieTag-VR-Quest.apk');

function fail(msg) {
  console.error(`\n✖ ${msg}`);
  process.exit(1);
}

function findUnity() {
  const candidates = [
    process.env.UNITY_EDITOR,
    path.join(process.env.ProgramFiles || 'C:\\Program Files', 'Unity', 'Hub', 'Editor', EDITOR_VERSION, 'Editor', 'Unity.exe'),
  ].filter(Boolean);
  const found = candidates.find((p) => fs.existsSync(p));
  if (!found) fail(`Unity ${EDITOR_VERSION} not found. Install it, or set UNITY_EDITOR to Unity.exe.`);
  return found;
}

/** True while a Unity editor has the project open (it holds Temp/UnityLockfile exclusively). */
function editorIsOpen() {
  const lock = path.join(PROJECT, 'Temp', 'UnityLockfile');
  if (!fs.existsSync(lock)) return false;
  try {
    fs.closeSync(fs.openSync(lock, 'r+'));
    return false;
  } catch {
    return true;
  }
}

function sendRequest(request) {
  fs.mkdirSync(path.dirname(REQUEST), { recursive: true });
  fs.writeFileSync(REQUEST, request);
}

function play(course) {
  if (course && !/^obstacle_[a-z]+$/.test(course)) fail(`Unknown course "${course}".`);
  const what = course ? `to start the course ${course}` : 'to press Play on the Menu scene';
  if (editorIsOpen()) {
    sendRequest(course ? `play ${course}` : 'play');
    console.log(`Unity is already open: asked it ${what}.`);
    return;
  }
  const unity = findUnity();
  console.log(`Starting Unity ${EDITOR_VERSION} ${what} (first start can take a few minutes)...`);
  const args = ['-projectPath', PROJECT, '-executeMethod', 'ZombieTag.EditorTools.PlayTest.Run'];
  if (course) args.push('-zt-course', course);
  spawn(unity, args, { detached: true, stdio: 'ignore' }).unref();
}

async function waitForResult(timeoutMs) {
  const start = Date.now();
  while (Date.now() - start < timeoutMs) {
    if (fs.existsSync(RESULT)) return fs.readFileSync(RESULT, 'utf8').trim();
    await new Promise((r) => setTimeout(r, 2000));
    process.stdout.write('.');
  }
  fail('The build did not finish in time.');
}

async function buildQuest() {
  if (fs.existsSync(RESULT)) fs.rmSync(RESULT);
  if (editorIsOpen()) {
    console.log('Unity is open: asking it to build the Quest APK');
    sendRequest('build-quest');
    return waitForResult(60 * 60 * 1000);
  }
  const unity = findUnity();
  const log = path.join(PROJECT, 'Logs', 'build-quest.log');
  console.log(`Building the Quest APK in the background (log: ${path.relative(ROOT, log)})`);
  const r = spawnSync(unity, ['-batchmode', '-quit', '-projectPath', PROJECT, '-buildTarget', 'Android',
    '-executeMethod', 'ZombieTag.EditorTools.Builds.BuildQuest', '-logFile', log], { stdio: 'inherit' });
  if (!fs.existsSync(RESULT)) fail(`The build stopped (exit ${r.status}). See ${log}`);
  return fs.readFileSync(RESULT, 'utf8').trim();
}

function adb(...args) {
  const sdkAdb = path.join(path.dirname(findUnity()), 'Data', 'PlaybackEngines', 'AndroidPlayer', 'SDK', 'platform-tools', 'adb.exe');
  const exe = fs.existsSync(sdkAdb) ? sdkAdb : 'adb';
  return spawnSync(exe, args, { encoding: 'utf8' });
}

async function quest() {
  const devices = adb('devices').stdout || '';
  const connected = devices.split('\n').slice(1).filter((l) => /\tdevice$/.test(l.trim()) || /\tdevice\r?$/.test(l));
  const unauthorized = /\tunauthorized/.test(devices);
  const result = await buildQuest();
  console.log(`\nBuild: ${result}`);
  if (!result.startsWith('ok')) fail('The Quest build failed. Open zombie tag horror/Zombietag-VR/Logs/build-quest.log or the Unity console.');

  if (connected.length === 0) {
    console.log(`\nThe APK is ready: ${APK}`);
    fail(unauthorized
      ? 'The Quest is connected but has not allowed this PC. Put the headset on and press "Allow" on USB debugging.'
      : 'No Quest connected. Turn on Developer Mode (Meta Horizon app), connect the Quest by USB-C, allow USB debugging, then press F5 again.');
  }
  console.log('Installing on the Quest...');
  const install = adb('install', '-r', APK);
  if (install.status !== 0) fail(`Install failed:\n${install.stdout}${install.stderr}`);
  adb('shell', 'am', 'force-stop', APP_ID);
  adb('shell', 'monkey', '-p', APP_ID, '-c', 'android.intent.category.LAUNCHER', '1');
  console.log('✔ Started Zombie Tag VR on the Quest. Put the headset on.');
}

// Always start from fresh game data (numbers, texts, maps) exported from the regular game.
const exp = spawnSync(process.execPath, ['--experimental-strip-types', '--no-warnings', path.join(ROOT, 'scripts', 'export-vr-data.ts')], { cwd: ROOT, stdio: 'inherit' });
if (exp.status !== 0) fail('Exporting the game data for VR failed.');

const mode = process.argv[2] || 'play';
if (mode === 'play') play(process.argv[3]);
else if (mode === 'quest') quest().catch((e) => fail(e.message));
else fail(`Unknown mode "${mode}". Use "play" or "quest".`);
