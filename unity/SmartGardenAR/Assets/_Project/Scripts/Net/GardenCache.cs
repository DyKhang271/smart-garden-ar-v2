using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using SmartGarden.Data;
using UnityEngine;

namespace SmartGarden.Net
{
    // Namespace includes a one-way key fingerprint: gardens and Mock never share data.
    public sealed class GardenCache
    {
        readonly string root;
        public string PhotoNamespace { get; }
        public GardenCache(string server, string key, bool mock)
        {
            using var hash = SHA256.Create();
            var id = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(server + "\n" + key))).Replace("-", "").Substring(0, 24);
            PhotoNamespace = mock ? "mock" : id;
            root = Path.Combine(Application.persistentDataPath, "gardens-v1", PhotoNamespace);
        }
        public List<PlantSummary> Plants()
        {
            try
            {
                var roster = Json.Read<List<PlantSummary>>(File.ReadAllText(Path.Combine(root, "plants.json")));
                if (roster != null && roster.All(plant => !string.IsNullOrWhiteSpace(plant?.Id))) return roster;
                return new List<PlantSummary>();
            }
            catch (Exception e) when (e is IOException || e is Newtonsoft.Json.JsonException) { return new List<PlantSummary>(); }
        }
        public void Save(List<PlantSummary> plants) => Write("plants.json", Encoding.UTF8.GetBytes(Json.Write(plants)));
        static string MarkerName(string marker, bool pdf)
        {
            if (marker == null || !Regex.IsMatch(marker, @"\Apot-[0-9]{2,}\z")) throw new ArgumentException(nameof(marker));
            string version = MarkerPng.IsMigratedSeed(marker) ? "-v2." : "-v1.";
            return marker + version + (pdf ? "pdf" : "png");
        }
        public byte[] Marker(string marker, bool pdf = false)
        {
            try { return File.ReadAllBytes(Path.Combine(root, MarkerName(marker, pdf))); }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { return null; }
        }
        public void SaveMarker(string marker, byte[] data, bool pdf = false) => Write(MarkerName(marker, pdf), data);
        void Write(string name, byte[] data)
        {
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, name);
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, data);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally
            {
                try { File.Delete(temporary); }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { }
            }
        }
    }
}
