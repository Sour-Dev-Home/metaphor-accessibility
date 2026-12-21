// The guidance demo's page (#2408): walks a visitor round a made-up level while the mod's own guidance code, running in
// .NET through Blazor's JS interop, plans the route and says when to beep and what to say. This file only moves the
// visitor, draws the map, plays the beeps (Web Audio) and speaks the lines (speechSynthesis and an aria-live log).
// README.md describes the API it calls.

const Assembly = 'Metaphor.GuidanceDemo.Web';
const TickMs = 50;           // the beacon's poll; GuidanceApi wants a tick at least this often
const WalkPerSecond = 200;   // game units
const TurnPerSecond = 2.4;   // radians
const LadderReach = 75;      // how near a ladder's end the visitor must be to climb it
const MuffleHertz = 1200;    // a muffled beep's low-pass, the mod's CueWave.MuffleHertz
const LongestStep = 0.1;     // seconds; a longer gap between ticks (a stall) moves no further, so no wall is skipped

const call = (method, ...args) => globalThis.DotNet.invokeMethodAsync(Assembly, method, ...args)
  .then(json => JSON.parse(json));

const page = {
  status: document.getElementById('status'),
  controls: document.getElementById('controls'),
  target: document.getElementById('target'),
  stop: document.getElementById('stop'),
  speak: document.getElementById('speak'),
  play: document.getElementById('play'),
  canvas: document.getElementById('view'),
  log: document.getElementById('log'),
};
const reducedMotion = globalThis.matchMedia('(prefers-reduced-motion: reduce)');

let level;                   // the level's JSON, for the floors and ladders the page walks on
let visitor;                 // { x, y, z, heading }
const held = new Set();      // arrow keys down
const tapped = new Set();    // arrow keys pressed since the last tick, so a tap shorter than a tick still moves
let audio;                   // the AudioContext, made on the first key or click (browsers allow sound only then)
let beep;                    // the sounding beep's nodes, or undefined
let ring = 0;                // the beep ring's age in ticks, drawn only when motion is welcome
let busy = false;            // a tick is in flight; the next waits rather than overlap
let lastBump = 0;

// ---- Lines: every one goes in the log; spoken too when the box is ticked. ----

function say(lines = []) {
  for (const { text, interrupt } of lines) {
    const item = document.createElement('li');
    item.textContent = text;
    page.log.append(item);
    page.log.scrollTop = page.log.scrollHeight;
    if (page.speak.checked && 'speechSynthesis' in globalThis) {
      if (interrupt) {
        speechSynthesis.cancel();
      }
      speechSynthesis.speak(new SpeechSynthesisUtterance(text));
    }
  }
}

// ---- The beep: pitch, volume and pan or HRTF placement from the API's pulse. The mod's finer low-pass and head
// shadow aren't in the pulse, so a muffled beep gets the plain muffle. ----

function sound() {
  audio ??= new AudioContext();
  if (audio.state === 'suspended') {
    audio.resume();
  }
  return audio;
}

function startBeep(pulse) {
  stopBeep();
  const context = sound();
  const tone = context.createOscillator();
  tone.frequency.value = pulse.hertz;
  const gain = context.createGain();
  gain.gain.value = 0.25 * pulse.volume / 100;
  let place;
  if (pulse.hrtf) {
    // The API's bearing is left positive and its elevation up positive; Web Audio's listener faces -Z with +X right.
    place = new PannerNode(context, {
      panningModel: 'HRTF',
      positionX: -Math.sin(pulse.bearing) * Math.cos(pulse.elevation),
      positionY: Math.sin(pulse.elevation),
      positionZ: -Math.cos(pulse.bearing) * Math.cos(pulse.elevation),
    });
  } else {
    place = new StereoPannerNode(context, { pan: pulse.pan });
  }
  let chain = tone.connect(gain).connect(place);
  if (pulse.muffled) {
    chain = chain.connect(new BiquadFilterNode(context, { type: 'lowpass', frequency: MuffleHertz }));
  }
  chain.connect(context.destination);
  tone.start();
  beep = { tone };
  ring = 1;
}

function stopBeep() {
  beep?.tone.stop();
  beep = undefined;
}

function bump() {
  const now = performance.now();
  if (now - lastBump < 400) {
    return;
  }
  lastBump = now;
  const context = sound();
  const tone = new OscillatorNode(context, { frequency: 110, type: 'square' });
  const gain = new GainNode(context, { gain: 0.08 });
  tone.connect(gain).connect(context.destination);
  tone.start();
  tone.stop(context.currentTime + 0.08);
}

// ---- Walking: the level's floors, ladders and the visitor. ----

function floorAt(y) {
  return level.floors.find(floor => floor.height === y);
}

function walkable(x, y, z) {
  const floor = floorAt(y);
  if (!floor) {
    return false;
  }
  const column = Math.floor((x - level.origin[0]) / level.cellSize);
  const row = Math.floor((z - level.origin[2]) / level.cellSize);
  return floor.rows[row]?.[column] === '.';
}

function ladders() {
  return level.world.fields.flatMap(field => field.ladders ?? []).filter(ladder => ladder.on !== false);
}

// Moves to the other end of a ladder the visitor is standing at, as the beacon asks at a ladder crossing.
function climb() {
  for (const ladder of ladders()) {
    for (const [from, to] of [[ladder.bottom, ladder.top], [ladder.top, ladder.bottom]]) {
      const near = Math.hypot(visitor.x - from[0], visitor.z - from[2]) <= LadderReach;
      if (near && visitor.y === from[1]) {
        [visitor.x, visitor.y, visitor.z] = to;
        say([{ text: to[1] > from[1] ? 'Climbed up' : 'Climbed down', interrupt: false }]);
        return;
      }
    }
  }
  say([{ text: 'No ladder here', interrupt: false }]);
}

function move(seconds) {
  const down = key => held.has(key) || tapped.has(key);
  // Facing +Z, +X is on the visitor's left (the API's bearing is left positive), so turning left raises the heading.
  if (down('ArrowLeft')) {
    visitor.heading += TurnPerSecond * seconds;
  }
  if (down('ArrowRight')) {
    visitor.heading -= TurnPerSecond * seconds;
  }
  visitor.heading = Math.atan2(Math.sin(visitor.heading), Math.cos(visitor.heading));
  const step = (down('ArrowUp') ? 1 : 0) - (down('ArrowDown') ? 1 : 0);
  tapped.clear();
  if (step !== 0) {
    const x = visitor.x + Math.sin(visitor.heading) * step * WalkPerSecond * seconds;
    const z = visitor.z + Math.cos(visitor.heading) * step * WalkPerSecond * seconds;
    if (walkable(x, visitor.y, z)) {
      visitor.x = x;
      visitor.z = z;
    } else {
      bump();
    }
  }
}

function whereAmI() {
  // Clockwise, as a compass reads: the heading itself grows turning left.
  const degrees = Math.round(((-visitor.heading * 180 / Math.PI) % 360 + 360) % 360);
  const height = visitor.y === 0 ? 'on the ground' : `up at height ${visitor.y}`;
  say([{ text: `At ${Math.round(visitor.x)}, ${Math.round(visitor.z)}, ${height}, facing ${degrees} degrees`,
    interrupt: true }]);
}

// ---- The view: top-down, +Z up the screen and +X to the left, so the visitor's left is the screen's left. ----

function draw() {
  const floors = level.floors;
  const rows = floors[0].rows.length;
  const columns = floors[0].rows[0].length;
  const size = Math.min(page.canvas.width / columns, page.canvas.height / rows);
  const screen = (x, z) => [
    (columns - (x - level.origin[0]) / level.cellSize) * size,
    (rows - (z - level.origin[2]) / level.cellSize) * size,
  ];
  const g = page.canvas.getContext('2d');
  g.fillStyle = '#333';
  g.fillRect(0, 0, page.canvas.width, page.canvas.height);
  for (const floor of floors) {
    const current = floor.height === visitor.y;
    g.fillStyle = current ? '#e8e8e8' : '#777';
    floor.rows.forEach((line, row) => [...line].forEach((cell, column) => {
      if (cell === '.') {
        const [x, y] = screen(level.origin[0] + (column + 1) * level.cellSize,
          level.origin[2] + (row + 1) * level.cellSize);
        g.fillRect(x, y, size, size);
      }
    }));
  }
  g.fillStyle = '#b36b00';
  for (const ladder of ladders()) {
    for (const end of [ladder.bottom, ladder.top]) {
      const [x, y] = screen(end[0], end[2]);
      g.fillRect(x - 4, y - 4, 8, 8);
    }
  }
  g.fillStyle = '#0050c8';
  for (const option of page.target.options) {
    const [x, y] = screen(...option.dataset.at.split(',').map(Number).filter((_, i) => i !== 1));
    g.beginPath();
    g.arc(x, y, 6, 0, 2 * Math.PI);
    g.fill();
  }
  const [vx, vy] = screen(visitor.x, visitor.z);
  g.strokeStyle = '#c00000';
  g.fillStyle = '#c00000';
  g.lineWidth = 3;
  g.beginPath();
  g.arc(vx, vy, 7, 0, 2 * Math.PI);
  g.fill();
  g.beginPath();
  g.moveTo(vx, vy);
  g.lineTo(vx - Math.sin(visitor.heading) * 18, vy - Math.cos(visitor.heading) * 18);
  g.stroke();
  if (ring > 0 && !reducedMotion.matches) {
    g.lineWidth = 2;
    g.beginPath();
    g.arc(vx, vy, 7 + ring * 4, 0, 2 * Math.PI);
    g.stroke();
    ring = ring < 6 ? ring + 1 : 0;
  }
}

// ---- The tick: move, ask the beacon, sound and say what it answers. ----

// Shows a problem once, rather than rewriting the status (which screen readers may read again) on every tick.
function problem(text) {
  if (page.status.textContent !== text) {
    page.status.textContent = text;
  }
}

async function tick(seconds) {
  busy = true;
  try {
    move(Math.min(seconds, LongestStep));
    const answer = await call('Tick', performance.now(), visitor.x, visitor.y, visitor.z, visitor.heading);
    if (answer.error) {
      problem(answer.error);
      return;
    }
    if (answer.silenced) {
      stopBeep();
    }
    if (answer.pulse) {
      startBeep(answer.pulse);
    }
    say(answer.lines);
    draw();
  } catch (error) {
    problem(`A tick failed: ${error.message}`);
  } finally {
    busy = false;
  }
}

async function guide() {
  sound();
  const answer = await call('Guide', page.target.value, performance.now());
  if (answer.error) {
    problem(answer.error);
  }
  say(answer.lines);
}

async function stop() {
  stopBeep();
  const answer = await call('Stop', performance.now());
  if (answer.error) {
    problem(answer.error);
  }
  say(answer.lines);
}

// Runs a key's or button's action, showing a failure rather than leaving it unhandled.
function act(action) {
  Promise.resolve().then(action).catch(error => problem(`That didn't work: ${error.message}`));
}

const keys = {
  g: guide,
  s: stop,
  w: whereAmI,
  ' ': climb,
};

page.play.addEventListener('keydown', event => {
  if (event.altKey || event.ctrlKey || event.metaKey) {
    return;
  }
  if (event.key.startsWith('Arrow')) {
    held.add(event.key);
    tapped.add(event.key);
    event.preventDefault();
  } else if (keys[event.key.toLowerCase()]) {
    event.preventDefault();
    if (!event.repeat) {
      act(keys[event.key.toLowerCase()]);
    }
  }
});
page.play.addEventListener('keyup', event => held.delete(event.key));
page.play.addEventListener('blur', () => held.clear());
page.controls.addEventListener('submit', event => {
  event.preventDefault();
  act(guide);
});
page.stop.addEventListener('click', () => act(stop));
page.speak.addEventListener('change', () => {
  if (!page.speak.checked && 'speechSynthesis' in globalThis) {
    speechSynthesis.cancel();
  }
});

// Program.cs calls guidanceDemoReady once the app's assembly is loaded; Blazor.start() resolves before that.
const ready = new Promise(resolve => {
  globalThis.guidanceDemoReady = resolve;
});

async function start() {
  await globalThis.Blazor.start();
  await ready;
  const text = await globalThis.DotNet.invokeMethodAsync(Assembly, 'ExampleLevel');
  level = JSON.parse(text);
  const loaded = await call('Load', text);
  if (loaded.error) {
    page.status.textContent = `The level didn't load: ${loaded.error}`;
    return;
  }
  const [x, y, z] = loaded.start.at;
  visitor = { x, y, z, heading: loaded.start.heading };
  for (const thing of loaded.things) {
    const option = new Option(thing.name, thing.id);
    option.dataset.at = thing.at.join(',');
    page.target.append(option);
  }
  page.controls.hidden = false;
  page.status.textContent = 'Ready. Choose a place, then focus the courtyard and press G.';
  draw();
  let last = performance.now();
  setInterval(() => {
    if (busy) {
      return; // the last tick is still waiting on .NET; its time carries to the next
    }
    const now = performance.now();
    tick((now - last) / 1000);
    last = now;
  }, TickMs);
}

start().catch(error => {
  page.status.textContent = `The demo didn't start: ${error.message}`;
});
