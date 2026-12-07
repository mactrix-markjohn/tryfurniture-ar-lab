using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace TryFurniture
{
    [Serializable]
    public sealed class MarketplaceProduct
    {
        public string id, name, seller, modelUrl;
        public long priceKobo;
        public float widthCm, heightCm, depthCm;
        public bool demo, arReady;
    }

    [Serializable]
    public sealed class RoomItem
    {
        public string listingId;
        public float x, y, z, yaw;
    }

    [Serializable]
    public sealed class MarketplaceRoom
    {
        public string id, name, scanId;
        public RoomItem[] items;
    }

    public sealed class MarketplaceCatalogue
    {
        [Serializable] private sealed class Products { public MarketplaceProduct[] products; }
        [Serializable] private sealed class Rooms { public MarketplaceRoom[] rooms; }
        [Serializable] private sealed class Error { public string error; }
        [Serializable] public sealed class Connection { public string id, code; public bool connected; }
        [Serializable] private sealed class DeviceRequest { public string action, id, token; }
        [Serializable] private sealed class ShareRequest { public string action = "share"; public string id; }
        [Serializable] private sealed class ShareResponse { public string url; }
        public sealed class RequestError : Exception
        {
            public long Status { get; }
            public RequestError(long status, string message) : base(message) => Status = status;
        }

        private readonly Uri origin;
        private string session;

        public MarketplaceCatalogue(Uri origin) => this.origin = origin;
        public bool Connected => session != null;
        public Uri Resolve(string path) => new(origin, path);
        public Task<Connection> StartConnection(string token, CancellationToken ct) =>
            Request<Connection>("/api/device", ct, new DeviceRequest { action = "start", token = token });

        public async Task<bool> Poll(string id, string token, CancellationToken ct)
        {
            var result = await Request<Connection>("/api/device", ct, new DeviceRequest { action = "poll", id = id, token = token });
            if (result.connected) session = token;
            return result.connected;
        }

        public async Task Disconnect(CancellationToken ct)
        {
            var token = session;
            session = null;
            if (token != null) await Request<Connection>("/api/device", ct, new DeviceRequest { action = "disconnect", token = token });
        }

        public async Task<MarketplaceProduct[]> LoadAsync(CancellationToken ct) =>
            (await Request<Products>("/api/listings", ct)).products;

        public async Task<MarketplaceRoom[]> LoadRooms(CancellationToken ct) =>
            (await Request<Rooms>("/api/rooms", ct)).rooms;

        public Task<MarketplaceRoom> Save(MarketplaceRoom room, CancellationToken ct) =>
            Request<MarketplaceRoom>("/api/rooms", ct, room);

        public Task<RoomShell> SaveScan(RoomShell shell, CancellationToken ct) =>
            Request<RoomShell>("/api/scans", ct, shell);

        public async Task<string> Share(string id, CancellationToken ct)
        {
            var result = await Request<ShareResponse>("/api/rooms", ct, new ShareRequest { id = id });
            return Resolve(result.url).AbsoluteUri;
        }

        private async Task<T> Request<T>(string path, CancellationToken ct, object body = null)
        {
            using var request = body == null ? UnityWebRequest.Get(Resolve(path)) :
                new UnityWebRequest(Resolve(path), "POST", new DownloadHandlerBuffer(),
                    new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body))));
            if (body != null) request.SetRequestHeader("Content-Type", "application/json");
            if (session != null) request.SetRequestHeader("Authorization", "Bearer " + session);
            request.timeout = 45;
            var operation = request.SendWebRequest();
            while (!operation.isDone)
            {
                if (ct.IsCancellationRequested)
                {
                    request.Abort();
                    ct.ThrowIfCancellationRequested();
                }
                await Awaitable.NextFrameAsync();
            }
            ct.ThrowIfCancellationRequested();
            if (request.result == UnityWebRequest.Result.Success)
                return JsonUtility.FromJson<T>(request.downloadHandler.text);

            string message = null;
            try { message = JsonUtility.FromJson<Error>(request.downloadHandler.text)?.error; }
            catch (ArgumentException) { }
            if (request.responseCode == 401) session = null;
            throw new RequestError(request.responseCode, message ?? (request.responseCode == 0
                ? "Can’t reach the marketplace. Check the server address and your connection."
                : $"The marketplace returned an error ({request.responseCode})."));
        }
    }
}
