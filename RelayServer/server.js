// IronSight FPS Room-Code Relay Server (zero external dependencies)
// Supports BOTH raw TCP (port 7778) and RFC 6455 WebSocket (ws:// / wss:// via Cloudflare/Render/Railway).
'use strict';

const net = require('net');
const crypto = require('crypto');

const PORT = parseInt(process.env.PORT || '7778', 10);
const CODE_ALPHABET = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
const WS_GUID = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';

const rooms = new Map(); // roomCode -> { code, hostConn, nextSlot, clients: Map<number, conn> }

function generateRoomCode() {
  for (let attempt = 0; attempt < 50; attempt++) {
    let code = '';
    for (let i = 0; i < 6; i++) {
      code += CODE_ALPHABET[Math.floor(Math.random() * CODE_ALPHABET.length)];
    }
    if (!rooms.has(code)) return code;
  }
  return ('IR' + Date.now().toString(36).toUpperCase()).slice(-6);
}

function makeFrame(slot, payload) {
  const frame = Buffer.allocUnsafe(4 + payload.length);
  frame.writeUInt16LE(slot, 0);
  frame.writeUInt16LE(payload.length, 2);
  payload.copy(frame, 4);
  return frame;
}

function encodeWsFrame(opcode, payloadBuf) {
  const len = payloadBuf.length;
  let hdr;
  if (len < 126) {
    hdr = Buffer.allocUnsafe(2);
    hdr[0] = 0x80 | opcode;
    hdr[1] = len;
  } else if (len < 65536) {
    hdr = Buffer.allocUnsafe(4);
    hdr[0] = 0x80 | opcode;
    hdr[1] = 126;
    hdr.writeUInt16BE(len, 2);
  } else {
    throw new Error('Frame too large');
  }
  return Buffer.concat([hdr, payloadBuf]);
}

function sendControl(conn, text) {
  if (!conn.socket || conn.socket.destroyed) return;
  if (conn.proto === 'ws') {
    conn.socket.write(encodeWsFrame(0x01, Buffer.from(text, 'utf8')));
  } else {
    conn.socket.write(text);
  }
}

function sendGameFrame(conn, slot, payload) {
  if (!conn || !conn.socket || conn.socket.destroyed) return;
  const raw = makeFrame(slot, payload);
  if (conn.proto === 'ws') {
    conn.socket.write(encodeWsFrame(0x02, raw));
  } else {
    conn.socket.write(raw);
  }
}

const server = net.createServer((socket) => {
  socket.setNoDelay(true);
  socket.setKeepAlive(true, 10000);

  const conn = {
    socket,
    proto: 'detect', // 'detect' | 'tcp' | 'ws'
    mode: 'handshake', // 'handshake' | 'host' | 'client' | 'closed'
    room: null,
    clientSlot: 0
  };

  let rxBuf = Buffer.alloc(0);
  let pktBuf = Buffer.alloc(0);
  let wsFragChunks = [];
  let wsFragOpcode = 0;

  const cleanup = () => {
    if (conn.mode === 'host' && conn.room) {
      for (const cs of conn.room.clients.values()) {
        try { cs.socket.destroy(); } catch {}
      }
      conn.room.clients.clear();
      rooms.delete(conn.room.code);
      console.log(`[Relay] Room ${conn.room.code} closed (host disconnected). Active rooms: ${rooms.size}`);
    } else if (conn.mode === 'client' && conn.room && conn.clientSlot > 0) {
      conn.room.clients.delete(conn.clientSlot);
      console.log(`[Relay] Client #${conn.clientSlot} left room ${conn.room.code}.`);
    }
    conn.room = null;
    conn.mode = 'closed';
  };

  socket.on('error', cleanup);
  socket.on('close', cleanup);

  const handleHandshakeLine = (line) => {
    const parts = line.split(/\s+/);
    const cmd = (parts[0] || '').toUpperCase();

    if (cmd === 'HOST') {
      let code = (parts[1] || '').toUpperCase().replace(/[^A-Z0-9]/g, '').slice(0, 8);
      if (!code || rooms.has(code)) code = generateRoomCode();
      conn.room = { code, hostConn: conn, nextSlot: 1, clients: new Map() };
      rooms.set(code, conn.room);
      conn.mode = 'host';
      sendControl(conn, `OK ${code}\n`);
      console.log(`[Relay/${conn.proto}] Room ${code} hosted by ${socket.remoteAddress}. Active rooms: ${rooms.size}`);
      return true;
    }

    if (cmd === 'JOIN') {
      const code = (parts[1] || '').toUpperCase().trim();
      const target = rooms.get(code);
      if (!target) {
        sendControl(conn, 'ERR Room not found\n');
        socket.end();
        return false;
      }
      if (target.clients.size >= 32) {
        sendControl(conn, 'ERR Room full\n');
        socket.end();
        return false;
      }
      let slot = target.nextSlot++;
      if (target.nextSlot > 240) target.nextSlot = 1;
      while (target.clients.has(slot)) {
        slot = (slot % 240) + 1;
      }
      conn.room = target;
      conn.clientSlot = slot;
      conn.mode = 'client';
      target.clients.set(slot, conn);
      sendControl(conn, `OK ${slot}\n`);
      console.log(`[Relay/${conn.proto}] Client #${slot} (${socket.remoteAddress}) joined room ${code}`);
      return true;
    }

    sendControl(conn, 'ERR Unknown command\n');
    socket.end();
    return false;
  };

  const forwardBinaryChunk = (chunk) => {
    pktBuf = pktBuf.length === 0 ? chunk : Buffer.concat([pktBuf, chunk]);
    while (pktBuf.length >= 4) {
      const targetSlot = pktBuf.readUInt16LE(0);
      const payloadLen = pktBuf.readUInt16LE(2);
      if (payloadLen === 0 || payloadLen > 8192) {
        socket.destroy();
        return;
      }
      if (pktBuf.length < 4 + payloadLen) break;

      const payload = pktBuf.subarray(4, 4 + payloadLen);
      pktBuf = pktBuf.subarray(4 + payloadLen);

      if (conn.mode === 'host' && conn.room) {
        const clientConn = conn.room.clients.get(targetSlot);
        if (clientConn) sendGameFrame(clientConn, 0, payload);
      } else if (conn.mode === 'client' && conn.room) {
        if (conn.room.hostConn) sendGameFrame(conn.room.hostConn, conn.clientSlot, payload);
      }
    }
  };

  const processWsFrames = () => {
    while (rxBuf.length >= 2) {
      const b0 = rxBuf[0];
      const b1 = rxBuf[1];
      const fin = (b0 & 0x80) !== 0;
      const opcode = b0 & 0x0F;
      const masked = (b1 & 0x80) !== 0;
      let len = b1 & 0x7F;
      let offset = 2;

      if (len === 126) {
        if (rxBuf.length < 4) return;
        len = rxBuf.readUInt16BE(2);
        offset = 4;
      } else if (len === 127) {
        socket.destroy();
        return;
      }

      if (len > 16384) {
        socket.destroy();
        return;
      }

      const maskLen = masked ? 4 : 0;
      if (rxBuf.length < offset + maskLen + len) return;

      let payload = Buffer.from(rxBuf.subarray(offset + maskLen, offset + maskLen + len));
      if (masked) {
        const mask = rxBuf.subarray(offset, offset + 4);
        for (let i = 0; i < len; i++) {
          payload[i] ^= mask[i & 3];
        }
      }
      rxBuf = rxBuf.subarray(offset + maskLen + len);

      if (opcode === 0x08) {
        try { socket.write(encodeWsFrame(0x08, Buffer.alloc(0))); } catch {}
        socket.end();
        return;
      }
      if (opcode === 0x09) {
        socket.write(encodeWsFrame(0x0A, payload));
        continue;
      }
      if (opcode === 0x0A) continue;

      let effectiveOp = opcode;
      if (opcode === 0x00) {
        wsFragChunks.push(payload);
        if (!fin) continue;
        payload = Buffer.concat(wsFragChunks);
        wsFragChunks = [];
        effectiveOp = wsFragOpcode;
      } else if (!fin) {
        wsFragOpcode = opcode;
        wsFragChunks = [payload];
        continue;
      }

      if (effectiveOp === 0x01 && conn.mode === 'handshake') {
        const line = payload.toString('utf8').trim();
        if (!handleHandshakeLine(line)) return;
      } else if (effectiveOp === 0x02 && conn.mode !== 'handshake') {
        forwardBinaryChunk(payload);
      }
    }
  };

  socket.on('data', (chunk) => {
    rxBuf = rxBuf.length === 0 ? chunk : Buffer.concat([rxBuf, chunk]);

    if (conn.proto === 'detect') {
      if (rxBuf.length < 4) return;
      const prefix = rxBuf.subarray(0, 4).toString('ascii');
      if (prefix === 'GET ') {
        const hdrEnd = rxBuf.indexOf('\r\n\r\n');
        if (hdrEnd === -1) {
          if (rxBuf.length > 8192) socket.destroy();
          return;
        }
        const hdrText = rxBuf.subarray(0, hdrEnd).toString('utf8');
        rxBuf = rxBuf.subarray(hdrEnd + 4);
        const m = hdrText.match(/^sec-websocket-key:\s*(.+)$/im);
        if (!m) {
          socket.write('HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nConnection: close\r\n\r\nIronSight Relay Server OK\n');
          socket.end();
          return;
        }
        const accept = crypto.createHash('sha1').update(m[1].trim() + WS_GUID).digest('base64');
        socket.write(
          'HTTP/1.1 101 Switching Protocols\r\n' +
          'Upgrade: websocket\r\n' +
          'Connection: Upgrade\r\n' +
          `Sec-WebSocket-Accept: ${accept}\r\n\r\n`
        );
        conn.proto = 'ws';
      } else {
        conn.proto = 'tcp';
      }
    }

    if (conn.proto === 'ws') {
      processWsFrames();
      return;
    }

    // Raw TCP path
    if (conn.mode === 'handshake') {
      const nlIdx = rxBuf.indexOf(0x0A);
      if (nlIdx === -1) {
        if (rxBuf.length > 256) socket.destroy();
        return;
      }
      const line = rxBuf.subarray(0, nlIdx).toString('utf8').trim();
      rxBuf = rxBuf.subarray(nlIdx + 1);
      if (!handleHandshakeLine(line)) return;
    }

    if (rxBuf.length > 0 && conn.mode !== 'handshake') {
      const rem = rxBuf;
      rxBuf = Buffer.alloc(0);
      forwardBinaryChunk(rem);
    }
  });
});

server.listen(PORT, '0.0.0.0', () => {
  console.log(`IronSight Relay Server (TCP + WebSocket) listening on 0.0.0.0:${PORT}`);
});
