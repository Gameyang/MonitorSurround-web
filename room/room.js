import * as THREE from './three.module.js';

const post = (action, data = {}) => window.chrome.webview.postMessage({ action, ...data });
const vector = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z);
const radians = THREE.MathUtils.degToRad;
const labels = document.getElementById('labels');
const scene = new THREE.Scene();
const camera = new THREE.OrthographicCamera(-3, 3, 2, -2, 0.1, 200);
const renderer = createRenderer();
const screens = new Map();
const sourcesMap = new Map();
const ray = new THREE.Raycaster();
const pointer = new THREE.Vector2();
const floorY = -0.8;
const center = vector(0, -0.08, -0.16);
let state, gesture, view = 0, pitch, yaw, zoom, scale, frame;
let offsetX = 0, offsetY = 0;

function createRenderer() {
    try {
        const surface = new THREE.WebGLRenderer({ antialias: true, alpha: true });
        surface.setPixelRatio(Math.min(2, window.devicePixelRatio));
        surface.domElement.addEventListener('webglcontextlost', () => post('failed'));
        document.body.prepend(surface.domElement);
        return surface;
    } catch (error) {
        post('failed');
        throw error;
    }
}

function mesh(parent, geometry, material, position) {
    const result = new THREE.Mesh(geometry, material);
    result.position.copy(position);
    parent.add(result);
    return result;
}

function box(parent, material, width, height, depth, x, y, z) {
    return mesh(parent, new THREE.BoxGeometry(width, height, depth), material, vector(x, y, z));
}

function ring(parent, radius, tube, color, point) {
    const hoop = mesh(parent, new THREE.TorusGeometry(radius, tube, 8, 96),
        new THREE.MeshBasicMaterial({ color }), point);
    hoop.rotation.x = Math.PI / 2;
    return hoop;
}

function label(className, text) {
    const element = document.createElement('div');
    element.className = 'label ' + className;
    element.textContent = text;
    labels.append(element);
    return element;
}

function place(element, point, dx = 0, dy = 0) {
    const screen = point.clone().project(camera);
    const x = (1 + screen.x) * innerWidth / 2 + dx;
    const y = (1 - screen.y) * innerHeight / 2 + dy;
    element.style.left = x + 'px';
    element.style.top = y + 'px';
    return { x, y };
}

const sky = new THREE.HemisphereLight(0xe0f3ff, 0x516987, 2.2);
const key = new THREE.DirectionalLight(0xdfefff, 2.6);
key.position.set(-3, 6, 4);
scene.add(sky, key);
const grid = new THREE.GridHelper(48, 96, 0x537893, 0x334e65);
grid.material.transparent = true;
grid.material.opacity = 0.36;
grid.position.y = floorY;
scene.add(grid);
const floor = new THREE.Group();
scene.add(floor);
for (const r of [0.5, 1, 1.5, 2, 3])
    ring(floor, r, 0.0035, 0x27465e, vector(0, floorY, 0));

const steel = new THREE.MeshStandardMaterial({ color: 0x435a70, roughness: 0.55, metalness: 0.65 });
const casing = new THREE.MeshStandardMaterial({ color: 0x1b2b3b, roughness: 0.55 });
const trim = new THREE.MeshStandardMaterial({ color: 0x9bb1c8, metalness: 0.45 });
const listener = new THREE.Group();
scene.add(listener);
mesh(listener, new THREE.TorusGeometry(0.114, 0.018, 12, 50, Math.PI),
    trim, vector(0, 0.006, 0));
const ear = new THREE.MeshStandardMaterial({ color: 0xccdfef, metalness: 0.25 });
for (const sign of [-1, 1]) {
    const cup = mesh(listener, new THREE.CapsuleGeometry(0.036, 0.069, 4, 12), ear, vector(sign * 0.11, -0.023, 0));
    cup.rotation.z = sign * -0.13;
}
ring(listener, 0.18, 0.007, 0xa1c7df, vector(0, -0.12, 0));
const languages = {
    ko: { room: '3D 공간', listener: '청취 위치', source: '음원', original: '원본', off: '꺼짐', up: '위', front: '앞' },
    en: { room: '3D room', listener: 'Listener', source: 'Source', original: 'Main', off: 'Off', up: 'Up', front: 'Front' },
    ja: { room: '3D 空間', listener: '聴取位置', source: '音源', original: '既定', off: 'オフ', up: '上', front: '前' },
    'zh-CN': { room: '3D 空间', listener: '聆听位置', source: '声源', original: '原始', off: '关闭', up: '上方', front: '前方' }
};
let words = languages.ko;
const listenerLabel = label('listener', words.listener);

function lines(color, opacity) {
    const geometry = new THREE.BufferGeometry();
    const segments = new THREE.LineSegments(geometry,
        new THREE.LineBasicMaterial({ color, transparent: true, opacity }));
    segments.frustumCulled = false;
    scene.add(segments);
    return segments;
}

const spokes = lines(0x70c2cb, 0.38);
const facing = new THREE.ArrowHelper(vector(0, 0, 1), vector(), 0.42, 0x88fff0, 0.1, 0.09);
scene.add(facing);

function createSourceEntry(item) {
    const color = item.color || '#ffc777';
    const group = new THREE.Group();
    group.userData.sourceId = item.id;
    scene.add(group);
    const sphereMat = new THREE.MeshBasicMaterial({ color });
    const sphere = mesh(group, new THREE.SphereGeometry(0.07, 24, 16), sphereMat, vector());
    const ringMat = new THREE.MeshBasicMaterial({ color });
    const hoop = mesh(group, new THREE.TorusGeometry(0.14, 0.008, 8, 96), ringMat, vector());
    hoop.rotation.x = Math.PI / 2;
    const line = lines(color, 0.78);
    const badge = label('source', '♪');
    const text = label('source-text', item.name || words.source);
    badge.dataset.sourceId = text.dataset.sourceId = item.id;
    return { group, sphere, sphereMat, hoop, ringMat, line, badge, text, item, truePos: vector(), visPos: vector() };
}

function disposeSourceEntry(entry) {
    entry.badge.remove();
    entry.text.remove();
    entry.group.traverse(node => {
        node.geometry?.dispose();
        node.material?.dispose();
    });
    entry.line.geometry?.dispose();
    entry.line.material?.dispose();
    scene.remove(entry.group);
    scene.remove(entry.line);
}

function setLines(object, points) {
    const position = object.geometry.getAttribute('position');
    if (position && position.count !== points.length) {
        object.geometry.dispose();
        object.geometry = new THREE.BufferGeometry();
    }
    object.geometry.setFromPoints(points);
}

// A local screen texture keeps the display faces distinguishable at shallow angles.
function wallpaper(color) {
    const canvas = document.createElement('canvas');
    canvas.width = 512;
    canvas.height = 300;
    const ctx = canvas.getContext('2d');
    const gradient = ctx.createLinearGradient(40, 0, 460, 280);
    gradient.addColorStop(0, '#11273f');
    gradient.addColorStop(1, color);
    ctx.fillStyle = gradient;
    ctx.fillRect(0, 0, 512, 300);
    for (let i = 0; i < 13; i++) {
        ctx.beginPath();
        ctx.moveTo(0, 78 + i * 12);
        ctx.bezierCurveTo(210, 335 - i * 8, 266, -45 + i * 15, 512, 55 + i * 13);
        ctx.lineTo(512, 300);
        ctx.lineTo(0, 300);
        ctx.fillStyle = 'rgba(11, 29, 55, .11)';
        ctx.fill();
        ctx.strokeStyle = 'rgba(199, 255, 250, .23)';
        ctx.lineWidth = 1.5;
        ctx.stroke();
    }
    const texture = new THREE.CanvasTexture(canvas);
    texture.colorSpace = THREE.SRGBColorSpace;
    return new THREE.MeshBasicMaterial({ map: texture });
}

const wallpapers = {
    regular: wallpaper('#37b9bb'),
    direct: wallpaper('#8c85e2'),
    muted: wallpaper('#66788d')
};

function createDisplay(index) {
    const root = new THREE.Group();
    root.userData.index = index;
    scene.add(root);
    const mount = new THREE.Group();
    root.add(mount);
    const edge = new THREE.MeshBasicMaterial();
    const outline = box(mount, edge, 1, 1, 1, 0, 0, -0.012);
    const body = box(mount, casing, 1, 1, 1, 0, 0, 0);
    const back = box(mount, steel, 1, 1, 1, 0, 0, -0.04);
    const face = mesh(mount, new THREE.PlaneGeometry(), wallpapers.regular, vector(0, 0, 0.031));
    const base = box(root, steel, 1, 1, 1, 0, 0, 0);
    const stem = box(root, steel, 1, 1, 1, 0, 0, 0);
    const feet = [-1, 1].map(() => box(root, steel, 1, 1, 1, 0, 0, 0));
    const title = label('device', '#' + index);
    const size = document.createElement('small');
    title.append(size);
    const left = label('driver', 'L');
    const right = label('driver', 'R');
    const tags = [title, left, right];
    for (const tag of tags) tag.dataset.index = index;
    return { root, mount, edge, outline, body, back, face, base, stem, feet, title, size, left, right, tags };
}

function updateDisplay(item) {
    if (!screens.has(item.index)) screens.set(item.index, createDisplay(item.index));
    const model = screens.get(item.index);
    const { root, mount, body, back, face, outline, edge, base, stem, feet, size, tags } = model;
    const panel = item.panel;
    const width = panel?.Width ?? Math.max(0.28, item.right[0] - item.left[0]);
    const height = panel?.Height ?? 0.18;
    const roll = panel?.Rotation ?? 0;
    const vertical = roll % 180 !== 0;
    const tall = vertical ? width : height;
    const wide = vertical ? height : width;
    const tv = width > 0.9;
    const selected = item.index === state.selected;
    const color = item.original ? '#b5acff' : item.enabled ? '#7ceddd' : '#99abbc';
    root.position.fromArray(item.center);
    root.rotation.y = radians(panel?.Yaw ?? 0);
    if (selected && panel) {
        facing.visible = true;
        facing.position.copy(root.position);
        facing.setDirection(vector(0, 0, 1).applyQuaternion(root.quaternion));
        facing.setColor(new THREE.Color(color));
    }
    mount.rotation.z = -radians(roll);
    body.scale.set(width + 0.026, height + 0.026, 0.058);
    back.scale.set(width * 0.48, height * 0.52, 0.025);
    outline.scale.set(width + (selected ? 0.056 : 0.035), height + (selected ? 0.056 : 0.035), 0.026);
    edge.color.set(selected ? color : '#526f84');
    face.scale.set(width, height, 1);
    face.material = item.original ? wallpapers.direct : item.enabled ? wallpapers.regular : wallpapers.muted;
    base.visible = stem.visible = !tv;
    base.scale.set(Math.min(0.33, wide * 0.54), 0.024, 0.17);
    base.position.set(0, -tall / 2 - 0.14, 0);
    stem.scale.set(0.055, 0.16, 0.045);
    stem.position.set(0, -tall / 2 - 0.065, -0.026);
    for (const [i, foot] of feet.entries()) {
        foot.visible = tv;
        foot.scale.set(0.032, 0.104, 0.16);
        foot.position.set((i - 0.5) * wide * 0.76, -tall / 2 - 0.047, 0);
        foot.rotation.z = i ? 0.45 : -0.45;
    }
    model.top = tall / 2 + 0.015;
    model.halfWidth = wide / 2;
    size.textContent = item.original ? words.original : !item.enabled ? words.off : panel ? Math.round(panel.Inches) + '″' : '';
    for (const tag of tags) {
        tag.style.color = color;
        tag.classList.toggle('selected', selected);
    }
    root.updateMatrixWorld();
}

function updateState(next) {
    state = next;
    for (const [index, model] of screens) {
        if (state.speakers.some(item => item.index === index)) continue;
        for (const tag of model.tags) tag.remove();
        model.root.traverse(node => node.geometry?.dispose());
        model.edge.dispose();
        scene.remove(model.root);
        screens.delete(index);
    }
    const points = [];
    facing.visible = false;
    for (const item of state.speakers) {
        updateDisplay(item);
        const p = vector().fromArray(item.center);
        points.push(vector(), p, p, vector(p.x, floorY, p.z));
    }
    if (points.length) setLines(spokes, points);
    spokes.visible = points.length > 0;

    const sourceList = Array.isArray(state.sources) && state.sources.length
        ? state.sources
        : [{ id: 'default', name: words.source, position: state.music, displayIndex: null, autoTracked: false, active: true, color: '#ffc777' }];

    for (const [id, entry] of sourcesMap) {
        if (sourceList.some(item => item.id === id)) continue;
        disposeSourceEntry(entry);
        sourcesMap.delete(id);
    }

    const anchoredGroups = new Map();
    for (const item of sourceList) {
        if (item.autoTracked && item.displayIndex != null && screens.has(item.displayIndex)) {
            if (!anchoredGroups.has(item.displayIndex)) anchoredGroups.set(item.displayIndex, []);
            anchoredGroups.get(item.displayIndex).push(item);
        }
    }

    for (const item of sourceList) {
        if (!sourcesMap.has(item.id)) sourcesMap.set(item.id, createSourceEntry(item));
        const entry = sourcesMap.get(item.id);
        entry.item = item;
        entry.truePos.fromArray(item.position);
        const visPos = entry.truePos.clone();
        if (item.autoTracked && item.displayIndex != null && screens.has(item.displayIndex)) {
            const group = anchoredGroups.get(item.displayIndex);
            const slot = group.indexOf(item);
            const lateral = group.length > 1 ? (slot - (group.length - 1) / 2) * 0.22 : 0;
            const dispRoot = screens.get(item.displayIndex).root;
            visPos.add(vector(lateral, 0, 0.11).applyQuaternion(dispRoot.quaternion));
        }
        entry.visPos.copy(visPos);
        entry.group.position.copy(visPos);

        const color = item.color || '#ffc777';
        entry.sphereMat.color.set(color);
        entry.ringMat.color.set(color);
        entry.line.material.color.set(color);
        entry.line.material.opacity = state.effect && item.active ? 0.85 : 0.38;
        setLines(entry.line, [vector(), visPos, visPos, vector(visPos.x, floorY, visPos.z)]);

        const isSelected = state.selected === 0 && state.selectedSource === item.id;
        entry.badge.style.background = color;
        entry.badge.style.boxShadow = `0 0 16px ${color}70`;
        entry.badge.classList.toggle('selected', isSelected);
        entry.badge.classList.toggle('idle', !item.active);
        entry.text.style.color = color;
        entry.text.classList.toggle('idle', !item.active);
        entry.text.textContent = item.id === 'default'
            ? words.source
            : item.autoTracked && item.displayIndex != null
                ? `${item.name} · #${item.displayIndex}`
                : item.name;
    }
    schedule();
}

function setView(next) {
    view = next;
    pitch = view === 1 ? Math.PI / 2 : view === 2 ? 0 : 0.81;
    yaw = view === 0 ? 0.46 : 0;
    zoom = 1;
    schedule();
}

function updateCamera() {
    const radial = 70 * Math.cos(pitch);
    camera.position.set(radial * Math.sin(yaw), 70 * Math.sin(pitch), radial * Math.cos(yaw)).add(center);
    camera.up.set(-Math.sin(yaw) * Math.sin(pitch), Math.cos(pitch), -Math.cos(yaw) * Math.sin(pitch));
    camera.lookAt(center);
    camera.updateMatrixWorld();
    // Fit physical corners, and freeze scale while moving so the cursor stays on the object.
    if (!gesture || !scale) {
        const bounds = new THREE.Box3();
        const include = point => {
            const p = camera.worldToLocal(point.clone());
            bounds.expandByPoint(p);
        };
        include(vector());
        include(vector(0, floorY, 0.36));
        for (const entry of sourcesMap.values())
            include(entry.group.position);
        for (const model of screens.values()) {
            for (const side of [-1, 1]) {
                for (const height of [model.top, -model.top - 0.14])
                    include(model.root.localToWorld(vector(side * model.halfWidth, height, 0)));
            }
        }
        const size = bounds.getSize(vector());
        const mid = bounds.getCenter(vector());
        offsetX = mid.x;
        offsetY = mid.y;
        scale = Math.max(1, Math.min((innerWidth - 52) / Math.max(2.6, size.x),
            (innerHeight - 74) / Math.max(1.9, size.y)) * zoom);
    }
    camera.right = offsetX + innerWidth / (2 * scale);
    camera.left = offsetX - innerWidth / (2 * scale);
    camera.top = offsetY + innerHeight / (2 * scale);
    camera.bottom = offsetY - innerHeight / (2 * scale);
    camera.updateProjectionMatrix();
    const front = view === 2;
    grid.rotation.x = front ? Math.PI / 2 : 0;
    grid.position.y = front ? 0 : floorY;
    grid.position.z = front ? -3 : 0;
    floor.visible = !front;
    document.getElementById('axis').textContent = front ? words.up : words.front;
    document.getElementById('arrow').style.transform = 'rotate(' + yaw + 'rad)';
    const ruler = document.getElementById('ruler');
    let step = 0.5;
    while (step * scale < 32) step *= 2;
    while (step * scale > 95) step /= 2;
    ruler.textContent = step + ' m';
    ruler.style.width = step * scale + 'px';
}

function render() {
    frame = 0;
    if (!state || !innerWidth || !innerHeight) return;
    updateCamera();
    const occupied = [];
    for (const entry of sourcesMap.values()) {
        const sourcePoint = place(entry.badge, entry.group.position);
        occupied.push({ ...sourcePoint, w: 17, h: 17 });
    }
    const listenerPoint = place(listenerLabel, vector(), 0, 29);
    occupied.push({ x: listenerPoint.x, y: listenerPoint.y - 19, w: 28, h: 30 });
    for (const item of state.speakers) {
        const model = screens.get(item.index);
        // These are the exact audio-engine coordinates, including panel roll and yaw.
        const left = place(model.left, vector().fromArray(item.left));
        const right = place(model.right, vector().fromArray(item.right));
        const close = Math.abs(left.x - right.x) < 12 && Math.abs(left.y - right.y) < 12;
        for (const [mark, p] of [[model.left, left], [model.right, right]]) {
            mark.classList.toggle('tiny', close);
            occupied.push({ ...p, w: 7, h: 7 });
        }
    }
    // Place labels around the projected geometry, including stacked monitors.
    function badge(tag, origin, w, candidates) {
        for (const [dx, dy] of candidates) {
            const p = place(tag, origin, dx, dy);
            if (p.x < w || p.x > innerWidth - w || p.y < 9 || p.y > innerHeight - 9) continue;
            if (occupied.some(rect => Math.abs(p.x - rect.x) < w + rect.w && Math.abs(p.y - rect.y) < 10 + rect.h))
                continue;
            occupied.push({ ...p, w, h: 10 });
            tag.hidden = false;
            return;
        }
        tag.hidden = true;
    }
    for (const model of screens.values()) {
        const top = model.root.localToWorld(vector(0, model.top, 0));
        const side = model.halfWidth * scale + 36;
        badge(model.title, top, 26, [[0, -15], [-side, 0], [side, 0], [0, -36], [0, 10], [-side, 20], [side, 20]]);
    }
    for (const entry of sourcesMap.values()) {
        const halfText = Math.max(14, Math.ceil(entry.text.offsetWidth / 2));
        const labelOffset = 26 + halfText;
        badge(entry.text, entry.group.position, halfText, [[labelOffset, 0], [-labelOffset, 0], [0, -30], [0, 30]]);
    }
    renderer.render(scene, camera);
}

function schedule() {
    if (!frame) frame = requestAnimationFrame(render);
}

function resize() {
    renderer.setSize(Math.max(1, innerWidth), Math.max(1, innerHeight));
    schedule();
}

function pointRay(event) {
    pointer.set(2 * event.clientX / innerWidth - 1, 1 - 2 * event.clientY / innerHeight);
    ray.setFromCamera(pointer, camera);
    return ray.ray;
}

function hit(event) {
    const sourceTag = event.target.closest('[data-source-id]');
    if (sourceTag) return { kind: 'source', id: sourceTag.dataset.sourceId };
    const tag = event.target.closest('[data-index]');
    if (tag) return { kind: 'speaker', index: Number(tag.dataset.index) };
    pointRay(event);
    const objects = [
        ...Array.from(sourcesMap.values(), s => s.group),
        ...Array.from(screens.values(), s => s.root)
    ];
    const hits = ray.intersectObjects(objects);
    if (!hits.length) return null;
    let node = hits[0].object;
    while (node.parent !== scene) node = node.parent;
    if (node.userData.sourceId != null) return { kind: 'source', id: node.userData.sourceId };
    return { kind: 'speaker', index: node.userData.index };
}

window.addEventListener('pointerdown', event => {
    if (!state || gesture || (event.button !== 0 && event.button !== 2)) return;
    let target = hit(event);
    const panel = event.button === 2 && target?.kind === 'speaker'
        ? state.speakers.find(item => item.index === target.index)?.panel
        : null;
    if (event.button === 2 && !panel) target = null;
    const start = { x: event.clientX, y: event.clientY, yaw, pitch, pointerId: event.pointerId };
    if (target?.kind === 'source') {
        const entry = sourcesMap.get(target.id);
        post('selectSource', { sourceId: target.id });
        start.sourceId = target.id;
        start.position = entry.truePos.clone();
        const normal = view === 2 ? vector(0, 0, 1) : vector(0, 1, 0);
        start.plane = new THREE.Plane().setFromNormalAndCoplanarPoint(normal, entry.group.position.clone());
        start.intersection = pointRay(event).intersectPlane(start.plane, vector());
        start.vertical = event.shiftKey;
    } else if (target?.kind === 'speaker') {
        const index = target.index;
        post('select', { index });
        start.index = index;
        if (panel) start.panelYaw = panel.Yaw;
        start.position = screens.get(index).root.position.clone();
        const normal = view === 2 ? vector(0, 0, 1) : vector(0, 1, 0);
        start.plane = new THREE.Plane().setFromNormalAndCoplanarPoint(normal, start.position);
        start.intersection = pointRay(event).intersectPlane(start.plane, vector());
        start.vertical = event.shiftKey;
    } else {
        start.orbit = true;
    }
    gesture = start;
    document.body.setPointerCapture(event.pointerId);
    document.body.style.cursor = start.orbit ? 'grabbing' : panel ? 'ew-resize' : start.vertical ? 'ns-resize' : 'move';
});

window.addEventListener('pointermove', event => {
    if (!state) return;
    if (!gesture) {
        document.body.style.cursor = hit(event) == null ? 'grab' : 'pointer';
        return;
    }
    if (gesture.pointerId !== event.pointerId) return;
    const dx = event.clientX - gesture.x;
    const dy = event.clientY - gesture.y;
    if (gesture.panelYaw != null) {
        post('turn', { index: gesture.index, angle: gesture.panelYaw + dx });
        return;
    }
    if (gesture.orbit) {
        if (view !== 0) post('orbit');
        view = 0;
        yaw = gesture.yaw - dx * 0.012;
        pitch = THREE.MathUtils.clamp(gesture.pitch + dy * 0.012, 0.15, Math.PI / 2);
        schedule();
        return;
    }
    const position = gesture.position.clone();
    if (gesture.vertical) {
        position.y -= dy / (scale * Math.max(0.42, Math.cos(pitch)));
    } else {
        const point = pointRay(event).intersectPlane(gesture.plane, vector());
        if (!point || !gesture.intersection) return;
        position.add(point.sub(gesture.intersection));
    }
    if (gesture.sourceId != null)
        post('moveSource', { sourceId: gesture.sourceId, point: position.toArray() });
    else
        post('move', { index: gesture.index, point: position.toArray() });
});

function release() {
    gesture = null;
    document.body.style.cursor = 'grab';
    schedule();
}
window.addEventListener('lostpointercapture', release);
window.addEventListener('blur', release);
window.addEventListener('contextmenu', event => event.preventDefault());
window.addEventListener('wheel', event => {
    event.preventDefault();
    if (gesture) return;
    zoom = THREE.MathUtils.clamp(zoom * Math.exp(-event.deltaY * 0.0012), 0.35, 4);
    schedule();
}, { passive: false });
window.addEventListener('resize', resize);
window.chrome.webview.addEventListener('message', event => {
    if ('language' in event.data) {
        const code = event.data.language;
        if (!Object.hasOwn(languages, code)) return;
        document.documentElement.lang = code;
        words = languages[code];
        document.title = 'Monitor Surround · ' + words.room;
        listenerLabel.textContent = words.listener;
        if (state) updateState(state);
    }
    else if ('view' in event.data) setView(event.data.view);
    else if ('orbit' in event.data) {
        view = 0;
        yaw += radians(event.data.orbit);
        pitch = Math.max(0.22, pitch);
        schedule();
    }
    else updateState(event.data);
});

resize();
setView(0);
post('ready');
