using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.Networking
{
    public enum MatchMode : byte
    {
        Deathmatch = 0,
        GunGame = 1,
        TeamDeathmatch = 2,
        LaptopCapture = 3
    }

    public enum PacketType : byte
    {
        ConnectRequest = 1,
        ConnectAccept = 2,
        ConnectReject = 3,
        Disconnect = 4,
        Ack = 5,
        Ping = 6,
        Pong = 7,
        ClientInputState = 8,
        WorldSnapshot = 9,
        FireEvent = 10,
        DamageFeedback = 11,
        KillEvent = 12,
        WeaponPickupRequest = 13,
        WeaponPickupGranted = 14,
        MatchStateEvent = 15,
        PunchHello = 16,
        WeaponDropSpawn = 17,
        WeaponDropPickupRequest = 18,
        WeaponDropPickupGranted = 19,
        TeamChangeRequest = 20,
        WorldShotEffect = 21,
        RocketExplosion = 22,
        PropDestroyed = 23
    }

    public struct PlayerNetState
    {
        public byte PlayerId;
        public string Name;
        public byte Team;
        public Vector3 Position;
        public float Yaw;
        public float Pitch;
        public byte Health;
        public ushort Kills;
        public ushort Deaths;
        public WeaponId Weapon;
        public bool IsDead;
        public bool IsCrouching;
        public bool IsProne;
        public bool IsBot;
        public ushort PingMs;
        public byte CharSkinIndex;
        public byte HatIndex;
        public byte GlassesIndex;
    }

    public struct SpawnerNetState
    {
        public byte SpawnerId;
        public bool IsAvailable;
        public float RespawnRemaining;
    }

    /// <summary>
    /// Compact binary UDP serializer/deserializer for IronSight packets.
    /// Format: [Magic:2 ('I','S')][PacketType:1][ReliableSeq:4 (0 = unreliable)][Payload...]
    /// </summary>
    public static class UdpPacket
    {
        public const ushort ProtocolVersion = 1;
        private const byte Magic0 = (byte)'I';
        private const byte Magic1 = (byte)'S';

        public static byte[] BuildConnectRequest(
            uint reliableSeq,
            string playerName,
            byte preferredTeam = 0,
            byte charSkinIndex = 0,
            byte hatIndex = 0,
            byte glassesIndex = 0)
        {
            using var ms = new MemoryStream(64);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.ConnectRequest, reliableSeq);
            bw.Write(ProtocolVersion);
            bw.Write(playerName ?? "Player");
            bw.Write(preferredTeam);
            bw.Write(charSkinIndex);
            bw.Write(hatIndex);
            bw.Write(glassesIndex);
            return ms.ToArray();
        }

        public static byte[] BuildConnectAccept(
            uint reliableSeq,
            byte assignedId,
            ushort targetKills,
            MatchMode mode,
            byte hostId,
            string hostName,
            byte mapId = 0,
            byte timeOfDay = 1)
        {
            using var ms = new MemoryStream(68);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.ConnectAccept, reliableSeq);
            bw.Write(assignedId);
            bw.Write(targetKills);
            bw.Write((byte)mode);
            bw.Write(hostId);
            bw.Write(hostName ?? "Host");
            bw.Write(mapId);
            bw.Write(timeOfDay);
            return ms.ToArray();
        }

        public static byte[] BuildConnectReject(uint reliableSeq, string reason)
        {
            using var ms = new MemoryStream(64);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.ConnectReject, reliableSeq);
            bw.Write(reason ?? "Rejected");
            return ms.ToArray();
        }

        public static byte[] BuildDisconnect(uint reliableSeq, byte playerId)
        {
            using var ms = new MemoryStream(16);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.Disconnect, reliableSeq);
            bw.Write(playerId);
            return ms.ToArray();
        }

        public static byte[] BuildAck(uint ackedSeq)
        {
            using var ms = new MemoryStream(12);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.Ack, 0);
            bw.Write(ackedSeq);
            return ms.ToArray();
        }

        public static byte[] BuildPing(double clientTime)
        {
            using var ms = new MemoryStream(16);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.Ping, 0);
            bw.Write(clientTime);
            return ms.ToArray();
        }

        public static byte[] BuildPong(double echoedClientTime)
        {
            using var ms = new MemoryStream(16);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.Pong, 0);
            bw.Write(echoedClientTime);
            return ms.ToArray();
        }

        public static byte[] BuildPunchHello()
        {
            using var ms = new MemoryStream(8);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.PunchHello, 0);
            return ms.ToArray();
        }

        public static byte[] BuildClientInputState(
            uint stateSeq,
            Vector3 position,
            float yaw,
            float pitch,
            WeaponId weapon,
            bool isCrouching,
            bool isProne = false,
            byte charSkinIndex = 0,
            byte hatIndex = 0,
            byte glassesIndex = 0)
        {
            using var ms = new MemoryStream(48);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.ClientInputState, 0);
            bw.Write(stateSeq);
            WriteVector3(bw, position);
            bw.Write(yaw);
            bw.Write(pitch);
            bw.Write((byte)weapon);
            bw.Write(isCrouching);
            bw.Write(isProne);
            bw.Write(charSkinIndex);
            bw.Write(hatIndex);
            bw.Write(glassesIndex);
            return ms.ToArray();
        }

        public static byte[] BuildWorldSnapshot(
            uint serverTick,
            ushort targetKills,
            MatchMode mode,
            ushort blueScore,
            ushort redScore,
            byte laptopSpotIndex,
            byte laptopCapTeam,
            float laptopProgress,
            List<PlayerNetState> players,
            List<SpawnerNetState> spawners)
        {
            using var ms = new MemoryStream(512);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.WorldSnapshot, 0);
            bw.Write(serverTick);
            bw.Write(targetKills);
            bw.Write((byte)mode);
            bw.Write(blueScore);
            bw.Write(redScore);
            bw.Write(laptopSpotIndex);
            bw.Write(laptopCapTeam);
            bw.Write(laptopProgress);

            byte pCount = (byte)Mathf.Min(players.Count, 255);
            bw.Write(pCount);
            for (int i = 0; i < pCount; i++)
            {
                PlayerNetState p = players[i];
                bw.Write(p.PlayerId);
                bw.Write(p.Name ?? "Player");
                bw.Write(p.Team);
                WriteVector3(bw, p.Position);
                bw.Write(p.Yaw);
                bw.Write(p.Pitch);
                bw.Write(p.Health);
                bw.Write(p.Kills);
                bw.Write(p.Deaths);
                bw.Write((byte)p.Weapon);
                byte flags = 0;
                if (p.IsDead) flags |= 1;
                if (p.IsCrouching) flags |= 2;
                if (p.IsBot) flags |= 4;
                if (p.IsProne) flags |= 8;
                bw.Write(flags);
                bw.Write(p.PingMs);
                bw.Write(p.CharSkinIndex);
                bw.Write(p.HatIndex);
                bw.Write(p.GlassesIndex);
            }

            byte sCount = (byte)Mathf.Min(spawners.Count, 255);
            bw.Write(sCount);
            for (int i = 0; i < sCount; i++)
            {
                SpawnerNetState s = spawners[i];
                bw.Write(s.SpawnerId);
                bw.Write(s.IsAvailable);
                bw.Write(s.RespawnRemaining);
            }

            return ms.ToArray();
        }

        public static byte[] BuildFireEvent(
            uint reliableSeq,
            WeaponId weapon,
            Vector3 origin,
            Vector3 direction,
            bool isAds)
        {
            using var ms = new MemoryStream(40);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.FireEvent, reliableSeq);
            bw.Write((byte)weapon);
            WriteVector3(bw, origin);
            WriteVector3(bw, direction);
            bw.Write(isAds);
            return ms.ToArray();
        }

        public static byte[] BuildDamageFeedback(
            uint reliableSeq,
            byte shooterId,
            byte victimId,
            WeaponId weapon,
            ushort damage,
            bool isHeadshot,
            Vector3 rayOrigin,
            Vector3 hitPoint,
            byte victimNewHp)
        {
            using var ms = new MemoryStream(48);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.DamageFeedback, reliableSeq);
            bw.Write(shooterId);
            bw.Write(victimId);
            bw.Write((byte)weapon);
            bw.Write(damage);
            bw.Write(isHeadshot);
            WriteVector3(bw, rayOrigin);
            WriteVector3(bw, hitPoint);
            bw.Write(victimNewHp);
            return ms.ToArray();
        }

        public static byte[] BuildKillEvent(
            uint reliableSeq,
            byte killerId,
            string killerName,
            byte victimId,
            string victimName,
            WeaponId weapon,
            bool isHeadshot,
            ushort killerKills,
            ushort victimDeaths)
        {
            using var ms = new MemoryStream(96);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.KillEvent, reliableSeq);
            bw.Write(killerId);
            bw.Write(killerName ?? "Unknown");
            bw.Write(victimId);
            bw.Write(victimName ?? "Unknown");
            bw.Write((byte)weapon);
            bw.Write(isHeadshot);
            bw.Write(killerKills);
            bw.Write(victimDeaths);
            return ms.ToArray();
        }

        public static byte[] BuildWeaponPickupRequest(uint reliableSeq, byte spawnerId, byte replacedWeapon = 255)
        {
            using var ms = new MemoryStream(14);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.WeaponPickupRequest, reliableSeq);
            bw.Write(spawnerId);
            bw.Write(replacedWeapon);
            return ms.ToArray();
        }

        public static byte[] BuildWeaponPickupGranted(uint reliableSeq, byte playerId, byte spawnerId, WeaponId weapon)
        {
            using var ms = new MemoryStream(16);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.WeaponPickupGranted, reliableSeq);
            bw.Write(playerId);
            bw.Write(spawnerId);
            bw.Write((byte)weapon);
            return ms.ToArray();
        }

        public static byte[] BuildMatchStateEvent(uint reliableSeq, bool matchOver, byte winnerId, string winnerName)
        {
            using var ms = new MemoryStream(48);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.MatchStateEvent, reliableSeq);
            bw.Write(matchOver);
            bw.Write(winnerId);
            bw.Write(winnerName ?? "");
            return ms.ToArray();
        }

        public static byte[] BuildWeaponDropSpawn(uint reliableSeq, uint dropId, WeaponId weapon, Vector3 position, float lifetime)
        {
            using var ms = new MemoryStream(32);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.WeaponDropSpawn, reliableSeq);
            bw.Write(dropId);
            bw.Write((byte)weapon);
            WriteVector3(bw, position);
            bw.Write(lifetime);
            return ms.ToArray();
        }

        public static byte[] BuildWeaponDropPickupRequest(uint reliableSeq, uint dropId, byte replacedWeapon = 255)
        {
            using var ms = new MemoryStream(18);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.WeaponDropPickupRequest, reliableSeq);
            bw.Write(dropId);
            bw.Write(replacedWeapon);
            return ms.ToArray();
        }

        public static byte[] BuildWeaponDropPickupGranted(uint reliableSeq, byte playerId, uint dropId, WeaponId weapon)
        {
            using var ms = new MemoryStream(20);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.WeaponDropPickupGranted, reliableSeq);
            bw.Write(playerId);
            bw.Write(dropId);
            bw.Write((byte)weapon);
            return ms.ToArray();
        }

        public static byte[] BuildTeamChangeRequest(uint reliableSeq, byte desiredTeam)
        {
            using var ms = new MemoryStream(12);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.TeamChangeRequest, reliableSeq);
            bw.Write(desiredTeam);
            return ms.ToArray();
        }

        public static byte[] BuildWorldShotEffect(byte shooterId, WeaponId weapon, Vector3 origin, Vector3 dir, Vector3 hitEnd, bool drawTracer)
        {
            using var ms = new MemoryStream(52);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.WorldShotEffect, 0);
            bw.Write(shooterId);
            bw.Write((byte)weapon);
            WriteVector3(bw, origin);
            WriteVector3(bw, dir);
            WriteVector3(bw, hitEnd);
            bw.Write(drawTracer);
            return ms.ToArray();
        }

        public static byte[] BuildRocketExplosion(uint reliableSeq, byte shooterId, Vector3 pos, Vector3 normal)
        {
            using var ms = new MemoryStream(36);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.RocketExplosion, reliableSeq);
            bw.Write(shooterId);
            WriteVector3(bw, pos);
            WriteVector3(bw, normal);
            return ms.ToArray();
        }

        public static byte[] BuildPropDestroyed(uint reliableSeq, ushort propId)
        {
            using var ms = new MemoryStream(16);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.PropDestroyed, reliableSeq);
            bw.Write(propId);
            return ms.ToArray();
        }

        public static bool TryReadHeader(byte[] data, int length, out PacketType type, out uint reliableSeq, out BinaryReader reader)
        {
            type = default;
            reliableSeq = 0;
            reader = null;

            if (data == null || length < 7) return false;
            if (data[0] != Magic0 || data[1] != Magic1) return false;

            var ms = new MemoryStream(data, 0, length, false);
            reader = new BinaryReader(ms, Encoding.UTF8);
            reader.ReadByte(); // Magic0
            reader.ReadByte(); // Magic1
            type = (PacketType)reader.ReadByte();
            reliableSeq = reader.ReadUInt32();
            return true;
        }

        private static void WriteHeader(BinaryWriter bw, PacketType type, uint reliableSeq)
        {
            bw.Write(Magic0);
            bw.Write(Magic1);
            bw.Write((byte)type);
            bw.Write(reliableSeq);
        }

        public static void WriteVector3(BinaryWriter bw, Vector3 v)
        {
            bw.Write(v.x);
            bw.Write(v.y);
            bw.Write(v.z);
        }

        public static Vector3 ReadVector3(BinaryReader br)
        {
            return new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        }
    }
}
