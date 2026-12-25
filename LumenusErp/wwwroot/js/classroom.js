export function start(root, dotnet, teacher) {
    const el = key => root.querySelector('[data-' + key + ']');
    const canvas = root.querySelector('canvas'), ctx = canvas.getContext('2d');
    const [local, remote] = root.querySelectorAll('video');
    const color = root.querySelector('input');
    const send = data => dotnet.invokeMethodAsync('Relay', data).catch(() => close());
    let last, erase = false, stream, pc, peerReady = false, closed = false, candidates = [];
    function reset() {
        ctx.fillStyle = '#fff';
        ctx.fillRect(0,0,canvas.width,canvas.height);
    }
    reset();
    function point(e) {
        const r = canvas.getBoundingClientRect();
        return [Math.round((e.clientX-r.left)*canvas.width/r.width), Math.round((e.clientY-r.top)*canvas.height/r.height)];
    }
    canvas.onpointerdown = e => {
        canvas.setPointerCapture(e.pointerId);
        last = point(e);
        canvas.onpointermove(e);
    };
    canvas.onpointermove = e => {
        if (!last || !canvas.hasPointerCapture(e.pointerId)) return;
        const to = point(e);
        send({type:'draw', from:last, to, ink:erase?'#ffffff':color.value, erase});
        last = to;
    };
    canvas.onlostpointercapture = () => last = null;
    el('erase').onclick = () => {
        erase = !erase;
        el('erase').textContent = erase?'Карандаш':'Ластик';
    };
    el('clear').onclick = () => { if (confirm('Очистить доску для обоих участников?')) send({type:'clear'}); };
    el('save').onclick = () => el('save').href = canvas.toDataURL();
    el('state').textContent = 'Ожидаем участника';
    const hint = text => el('hint').textContent = text;
    function disconnect() {
        pc?.close();
        pc = null;
        candidates = [];
        remote.srcObject = null;
        remote.hidden = true;
    }
    function stop() {
        disconnect();
        stream?.getTracks().forEach(t => t.stop());
        stream = local.srcObject = null;
        local.hidden = el('mute').hidden = el('end').hidden = true;
        el('call').hidden = false;
        el('mute').textContent = 'Выключить микрофон';
        hint('');
    }
    function connect() {
        pc = new RTCPeerConnection();
        const active = pc;
        for (const track of stream.getTracks()) pc.addTrack(track, stream);
        pc.onicecandidate = e => { if (e.candidate && active === pc) send({type:'ice', data:e.candidate.toJSON()}); };
        pc.ontrack = e => { remote.srcObject = e.streams[0]; remote.hidden = false; };
        pc.onconnectionstatechange = () => {
            if (active.connectionState === 'connected') hint('На связи');
            if (active.connectionState === 'failed') hint('Нет прямого соединения. Для этой сети нужен TURN.');
        };
    }
    async function offer() {
        if (!teacher || !stream || !peerReady || pc) return;
        connect();
        await pc.setLocalDescription(await pc.createOffer());
        send({type:'offer', data:pc.localDescription.toJSON()});
    }
    if (!window.isSecureContext || !navigator.mediaDevices) {
        el('call').disabled = true;
        hint('Для камеры и микрофона откройте сайт через HTTPS.');
    }
    el('call').onclick = async () => {
        el('call').disabled = true;
        try {
            stream = await navigator.mediaDevices.getUserMedia({video:true,audio:true});
            if (closed) return stop();
            local.srcObject = stream;
            local.hidden = el('end').hidden = el('mute').hidden = false;
            el('call').hidden = true;
            hint('Ждём включения видео собеседником');
            send({type:'ready'});
            await offer();
        } catch { stop(); hint('Проверьте доступ к камере и микрофону.'); }
        finally { el('call').disabled = false; }
    };
    el('end').onclick = () => { stop(); send({type:'stop'}); };
    el('mute').onclick = () => {
        const mic = stream.getAudioTracks()[0];
        mic.enabled = !mic.enabled;
        el('mute').textContent = mic.enabled?'Выключить микрофон':'Включить микрофон';
    };
    async function receive(m) {
        if (closed) return;
        if (m.type === 'joined') {
            el('state').textContent = 'Оба в классе';
            if (stream) send({type:'ready'});
        } else if (m.type === 'left' || m.type === 'stop') {
            peerReady = false;
            disconnect();
            if (m.type === 'left') el('state').textContent = 'Ожидаем участника';
            if (stream) hint('Собеседник отключился. Ваша камера включена.');
        } else if (m.type === 'ready') {
            peerReady = true;
            await offer();
        } else if (m.type === 'offer' && stream && !teacher) {
            connect();
            await pc.setRemoteDescription(m.data);
            await pc.setLocalDescription(await pc.createAnswer());
            send({type:'answer',data:pc.localDescription.toJSON()});
        } else if (m.type === 'answer' && teacher && pc) await pc.setRemoteDescription(m.data);
        else if (m.type === 'ice' && stream) candidates.push(m.data);
        if (pc?.remoteDescription) while (candidates.length) await pc.addIceCandidate(candidates.shift());
    }
    let queue = Promise.resolve();
    function close() { closed = true; stop(); }
    return {
        close,
        receive(raw) {
            const m = JSON.parse(raw);
            if (m.type === 'clear') return reset();
            if (m.type === 'draw') {
                if (!Array.isArray(m.from) || !Array.isArray(m.to) || !/^#[a-f0-9]{6}$/i.test(m.ink)) return;
                ctx.lineCap = 'round';
                ctx.lineWidth = m.erase?34:4;
                ctx.strokeStyle = m.ink;
                ctx.beginPath();
                ctx.moveTo(...m.from);
                ctx.lineTo(...m.to);
                ctx.stroke();
            } else queue = queue.then(() => receive(m)).catch(() => hint('Не удалось установить связь. Перезапустите звонок.'));
        }
    };
}
