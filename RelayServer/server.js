// IronSight FPS Room-Code TCP Relay Server (zero external dependencies)
// Allows players behind Symmetric NAT / CGNAT to host & join via 6-character Room Codes.
'use strict';

const net = require('net');
const PORT = parseInt(process.env.PORT || '7778', 10);
const CODE_ALPHABET = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';

const rooms = new Map(); // roomCode -> { code, hostSocket, nextSlot, clients: Map<number, net.Socket> }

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

const server = net.createServer((socket) => {
  socket.setNoDelay(true);
  socket.setKeepAlive(true, 10000);

  let mode = 'handshake'; // 'handshake' | 'host' | 'client'
  let room = null;
  let clientSlot = 0;
  let rxBuf = Buffer.alloc(0);

  const cleanup = () => {
    if (mode === 'host' && room) {
      for (const cs of room.clients.values()) {
        try { cs.destroy(); } catch {}
      }
      room.clients.clear();
      rooms.delete(room.code);
      console.log(`[Relay] Room ${room.code} closed (host disconnected). Active rooms: ${rooms.size}`);
    } else if (mode === 'client' && room && clientSlot > 0) {
      room.clients.delete(clientSlot);
      console.log(`[Relay] Client #${clientSlot} left room ${room.code}.`);
    }
    room = null;
    mode = 'closed';
  };

  socket.on('error', cleanup);
  socket.on('close', cleanup);

  socket.on('data', (chunk) => {
    rxBuf = Buffer.concat([rxBuf, chunk]);

    if (mode === 'handshake') {
      const nlIdx = rxBuf.indexOf(0x0A); // '\n'
      if (nlIdx === -1) {
        if (rxBuf.length > 256) socket.destroy();
        return;
      }

      const line = rxBuf.subarray(0, nlIdx).toString('utf8').trim();
      rxBuf = rxBuf.subarray(nlIdx + 1);
      const parts = line.split(/\s+/);
      const cmd = (parts[0] || '').toUpperCase();

      if (cmd === 'HOST') {
        let code = (parts[1] || '').toUpperCase().replace(/[^A-Z0-9]/g, '').slice(0, 8);
        if (!code || rooms.has(code)) code = generateRoomCode();
        room = { code, hostSocket: socket, nextSlot: 1, clients: new Map() };
        rooms.set(code, room);
        mode = 'host';
        socket.write(`OK ${code}\n`);
        console.log(`[Relay] Room ${code} hosted by ${socket.remoteAddress}. Active rooms: ${rooms.size}`);
      } else if (cmd === 'JOIN') {
        const code = (parts[1] || '').toUpperCase().trim();
        const target = rooms.get(code);
        if (!target) {
          socket.write('ERR Room not found\n');
          socket.end();
          return;
        }
        if (target.clients.size >= 32) {
          socket.write('ERR Room full\n');
          socket.end();
          return;
        }
        let slot = target.nextSlot++;
        if (target.nextSlot > 240) target.nextSlot = 1;
        while (target.clients.has(slot)) {
          slot = (slot % 240) + 1;
        }
        room = target;
        clientSlot = slot;
        mode = 'client';
        target.clients.set(slot, socket);
        socket.write(`OK ${slot}\n`);
        console.log(`[Relay] Client #${slot} (${socket.remoteAddress}) joined room ${code}`);
      } else {
        socket.write('ERR Unknown command\n');
        socket.end();
        return;
      }
    }

    // Binary packet forwarding: [2B slotLE][2B lenLE][payload]
    while (rxBuf.length >= 4) {
      const targetSlot = rxBuf.readUInt16LE(0);
      const payloadLen = rxBuf.readUInt16LE(2);
      if (payloadLen === 0 || payloadLen > 8192) {
        socket.destroy();
        return;
      }
      if (rxBuf.length < 4 + payloadLen) break;

      const payload = rxBuf.subarray(4, 4 + payloadLen);
      rxBuf = rxBuf.subarray(4 + payloadLen);

      if (mode === 'host' && room) {
        const clientSock = room.clients.get(targetSlot);
        if (clientSock && !clientSock.destroyed) {
          clientSock.write(makeFrame(0, payload));
        }
      } else if (mode === 'client' && room) {
        if (room.hostSocket && !room.hostSocket.destroyed) {
          room.hostSocket.write(makeFrame(clientSlot, payload));
        }
      }
    }
  });
});

server.listen(PORT, '0.0.0.0', () => {
  console.log(`IronSight Relay Server listening on TCP 0.0.0.0:${PORT}`);
});
