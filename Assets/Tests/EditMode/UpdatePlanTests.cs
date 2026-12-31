using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using FourPillars.UI;
using NUnit.Framework;

namespace FourPillars.Tests
{
    public sealed class UpdatePlanTests
    {
        private string root;

        private string Installed(string name) => Path.Combine(root, "old", name);
        private string Built(string name) => Path.Combine(root, "new", name);

        [SetUp]
        public void MakeFolder()
        {
            root = Path.Combine(Path.GetTempPath(), "update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "old"));
        }

        [TearDown]
        public void DeleteFolder() => Directory.Delete(root, true);

        private static string Hash(byte[] bytes)
        {
            using SHA256 sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        private UpdatePlan Plan(byte[] old, byte[] result, string path, params long[] steps) => new UpdatePlan
        {
            viejos = new[] { new UpdatePlan.Source { i = 0, ruta = "a.bin", sha256 = Hash(old), bytes = old.Length } },
            archivos = new[] { new UpdatePlan.Target { ruta = path, sha256 = Hash(result), bytes = result.Length, pasos = steps } },
        };

        private void Build(UpdatePlan plan, byte[] arrived)
        {
            File.WriteAllBytes(Path.Combine(root, "data"), arrived);
            plan.Build(Installed, Path.Combine(root, "data"), Path.Combine(root, "new"), _ => { }, () => false);
        }

        [Test]
        public void BuildsAFileFromTheOldOneAndTheDownload()
        {
            byte[] old = { 1, 2, 3, 4, 5, 6 }, arrived = { 9, 8 }, result = { 3, 4, 9, 8, 1 };
            File.WriteAllBytes(Installed("a.bin"), old);
            UpdatePlan plan = Plan(old, result, "Data/a.bin", 0, 0, 2, 2, 1, 0, 2, 2, 0, 0, 0, 1);
            Assert.That(plan.Broken(Installed), Is.Empty);
            Build(plan, arrived);
            Assert.That(File.ReadAllBytes(Built("Data/a.bin")).SequenceEqual(result));
            Assert.That(plan.IsBuilt(Path.Combine(root, "new")));
        }

        [Test]
        public void NoticesADamagedFile()
        {
            File.WriteAllBytes(Installed("a.bin"), new byte[] { 7 });
            Assert.That(Plan(new byte[] { 1 }, new byte[] { 1 }, "a.bin").Broken(Installed), Is.EqualTo(new[] { 0 }));
        }

        [Test]
        public void NeverWritesOutsideItsFolder()
        {
            byte[] old = { 1 };
            File.WriteAllBytes(Installed("a.bin"), old);
            Assert.Throws<InvalidDataException>(() => Build(Plan(old, old, "../a.bin", 0, 0, 0, 1), Array.Empty<byte>()));
        }
    }
}
