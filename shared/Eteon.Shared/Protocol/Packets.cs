using System.Collections.Generic;
using System.IO;

namespace Eteon.Shared.Protocol
{
    /// <summary>
    /// Все сообщения протокола. Каждый тип умеет писать и читать себя
    /// через BinaryWriter/BinaryReader (строки — UTF-8 с префиксом длины).
    /// </summary>
    public static class PacketIO
    {
        public static void Write(this BinaryWriter w, Eteon.Shared.Vec3 v)
        {
            w.Write(v.X);
            w.Write(v.Y);
            w.Write(v.Z);
        }

        public static Eteon.Shared.Vec3 ReadVec3(this BinaryReader r)
        {
            return new Eteon.Shared.Vec3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        }
    }

    /// <summary>Состояние анимации/движения игрока.</summary>
    public enum MoveState : byte
    {
        Idle = 0,
        Walk = 1,
        Run = 2,
    }

    // ---------- Клиент -> Сервер ----------

    public struct RegisterRequest
    {
        public string Username;
        public string Password;

        public void Write(BinaryWriter w)
        {
            w.Write(Username ?? "");
            w.Write(Password ?? "");
        }

        public static RegisterRequest Read(BinaryReader r) => new RegisterRequest
        {
            Username = r.ReadString(),
            Password = r.ReadString(),
        };
    }

    public struct LoginRequest
    {
        public int ProtocolVersion;
        public string Username;
        public string Password;

        public void Write(BinaryWriter w)
        {
            w.Write(ProtocolVersion);
            w.Write(Username ?? "");
            w.Write(Password ?? "");
        }

        public static LoginRequest Read(BinaryReader r) => new LoginRequest
        {
            ProtocolVersion = r.ReadInt32(),
            Username = r.ReadString(),
            Password = r.ReadString(),
        };
    }

    public struct PlayerStateUpdate
    {
        public Eteon.Shared.Vec3 Position;
        public float Yaw;
        public MoveState MoveState;

        public void Write(BinaryWriter w)
        {
            w.Write(Position);
            w.Write(Yaw);
            w.Write((byte)MoveState);
        }

        public static PlayerStateUpdate Read(BinaryReader r) => new PlayerStateUpdate
        {
            Position = r.ReadVec3(),
            Yaw = r.ReadSingle(),
            MoveState = (MoveState)r.ReadByte(),
        };
    }

    public struct ChatSend
    {
        public string Text;

        public void Write(BinaryWriter w) => w.Write(Text ?? "");

        public static ChatSend Read(BinaryReader r) => new ChatSend { Text = r.ReadString() };
    }

    public struct Ping
    {
        public long ClientTimeMs;

        public void Write(BinaryWriter w) => w.Write(ClientTimeMs);

        public static Ping Read(BinaryReader r) => new Ping { ClientTimeMs = r.ReadInt64() };
    }

    // ---------- Сервер -> Клиент ----------

    public struct RegisterResponse
    {
        public bool Ok;
        public string Error;

        public void Write(BinaryWriter w)
        {
            w.Write(Ok);
            w.Write(Error ?? "");
        }

        public static RegisterResponse Read(BinaryReader r) => new RegisterResponse
        {
            Ok = r.ReadBoolean(),
            Error = r.ReadString(),
        };
    }

    public struct LoginResponse
    {
        public bool Ok;
        public int PlayerId;
        public Eteon.Shared.Vec3 SpawnPosition;
        public float SpawnYaw;
        public int Money;
        public string Error;

        public void Write(BinaryWriter w)
        {
            w.Write(Ok);
            w.Write(PlayerId);
            w.Write(SpawnPosition);
            w.Write(SpawnYaw);
            w.Write(Money);
            w.Write(Error ?? "");
        }

        public static LoginResponse Read(BinaryReader r) => new LoginResponse
        {
            Ok = r.ReadBoolean(),
            PlayerId = r.ReadInt32(),
            SpawnPosition = r.ReadVec3(),
            SpawnYaw = r.ReadSingle(),
            Money = r.ReadInt32(),
            Error = r.ReadString(),
        };
    }

    public struct SnapshotEntry
    {
        public int PlayerId;
        public Eteon.Shared.Vec3 Position;
        public float Yaw;
        public MoveState MoveState;
    }

    /// <summary>
    /// Дельта-снапшот, персональный для каждого клиента (interest management):
    /// Updates — игроки в радиусе видимости, чьё состояние изменилось (или
    /// впервые попали в зону); RemovedIds — игроки, ушедшие из зоны видимости.
    /// Отсутствие игрока в Updates означает «не изменился», а не «исчез».
    /// </summary>
    public struct WorldSnapshot
    {
        public uint ServerTick;
        public ushort TotalOnline;
        public List<SnapshotEntry> Updates;
        public List<int> RemovedIds;

        public void Write(BinaryWriter w)
        {
            w.Write(ServerTick);
            w.Write(TotalOnline);

            w.Write((ushort)(Updates?.Count ?? 0));
            if (Updates != null)
            {
                foreach (var p in Updates)
                {
                    w.Write(p.PlayerId);
                    w.Write(p.Position);
                    w.Write(p.Yaw);
                    w.Write((byte)p.MoveState);
                }
            }

            w.Write((ushort)(RemovedIds?.Count ?? 0));
            if (RemovedIds != null)
            {
                foreach (var id in RemovedIds)
                    w.Write(id);
            }
        }

        public static WorldSnapshot Read(BinaryReader r)
        {
            var snapshot = new WorldSnapshot
            {
                ServerTick = r.ReadUInt32(),
                TotalOnline = r.ReadUInt16(),
                Updates = new List<SnapshotEntry>(),
                RemovedIds = new List<int>(),
            };

            int updateCount = r.ReadUInt16();
            for (int i = 0; i < updateCount; i++)
            {
                snapshot.Updates.Add(new SnapshotEntry
                {
                    PlayerId = r.ReadInt32(),
                    Position = r.ReadVec3(),
                    Yaw = r.ReadSingle(),
                    MoveState = (MoveState)r.ReadByte(),
                });
            }

            int removedCount = r.ReadUInt16();
            for (int i = 0; i < removedCount; i++)
                snapshot.RemovedIds.Add(r.ReadInt32());

            return snapshot;
        }
    }

    public struct PlayerJoined
    {
        public int PlayerId;
        public string Username;
        public Eteon.Shared.Vec3 Position;
        public float Yaw;

        public void Write(BinaryWriter w)
        {
            w.Write(PlayerId);
            w.Write(Username ?? "");
            w.Write(Position);
            w.Write(Yaw);
        }

        public static PlayerJoined Read(BinaryReader r) => new PlayerJoined
        {
            PlayerId = r.ReadInt32(),
            Username = r.ReadString(),
            Position = r.ReadVec3(),
            Yaw = r.ReadSingle(),
        };
    }

    public struct PlayerLeft
    {
        public int PlayerId;

        public void Write(BinaryWriter w) => w.Write(PlayerId);

        public static PlayerLeft Read(BinaryReader r) => new PlayerLeft { PlayerId = r.ReadInt32() };
    }

    public struct ChatBroadcast
    {
        /// <summary>0 — системное сообщение сервера.</summary>
        public int SenderId;
        public string SenderName;
        public string Text;

        public void Write(BinaryWriter w)
        {
            w.Write(SenderId);
            w.Write(SenderName ?? "");
            w.Write(Text ?? "");
        }

        public static ChatBroadcast Read(BinaryReader r) => new ChatBroadcast
        {
            SenderId = r.ReadInt32(),
            SenderName = r.ReadString(),
            Text = r.ReadString(),
        };
    }

    public struct Pong
    {
        public long ClientTimeMs;
        public uint ServerTick;

        public void Write(BinaryWriter w)
        {
            w.Write(ClientTimeMs);
            w.Write(ServerTick);
        }

        public static Pong Read(BinaryReader r) => new Pong
        {
            ClientTimeMs = r.ReadInt64(),
            ServerTick = r.ReadUInt32(),
        };
    }

    public struct ServerMessage
    {
        public string Text;

        public void Write(BinaryWriter w) => w.Write(Text ?? "");

        public static ServerMessage Read(BinaryReader r) => new ServerMessage { Text = r.ReadString() };
    }

    public struct Kick
    {
        public string Reason;

        public void Write(BinaryWriter w) => w.Write(Reason ?? "");

        public static Kick Read(BinaryReader r) => new Kick { Reason = r.ReadString() };
    }

    // ---------- Работы ----------

    public struct JobStarted
    {
        public Eteon.Shared.Vec3 TargetPosition;
        public int Payout;
        public string PointName;

        public void Write(BinaryWriter w)
        {
            w.Write(TargetPosition);
            w.Write(Payout);
            w.Write(PointName ?? "");
        }

        public static JobStarted Read(BinaryReader r) => new JobStarted
        {
            TargetPosition = r.ReadVec3(),
            Payout = r.ReadInt32(),
            PointName = r.ReadString(),
        };
    }

    public struct JobCompleted
    {
        public int Payout;
        public int NewBalance;

        public void Write(BinaryWriter w)
        {
            w.Write(Payout);
            w.Write(NewBalance);
        }

        public static JobCompleted Read(BinaryReader r) => new JobCompleted
        {
            Payout = r.ReadInt32(),
            NewBalance = r.ReadInt32(),
        };
    }

    public struct JobCancelled
    {
        public string Reason;

        public void Write(BinaryWriter w) => w.Write(Reason ?? "");

        public static JobCancelled Read(BinaryReader r) => new JobCancelled { Reason = r.ReadString() };
    }
}
