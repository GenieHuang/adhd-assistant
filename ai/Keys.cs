using System;
using System.IO;
using System.Security;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

namespace Clementia
{
    internal static class Keys
    {
        private static string Folder { get { return Path.Combine(Path.GetDirectoryName(State.FilePath), "Keys"); } }

        internal static string FileName(string provider)
        {
            if (provider != "OpenAI" && provider != "DeepSeek") throw new ArgumentException();
            return Path.Combine(Folder, provider.ToLowerInvariant() + ".bin");
        }

        private static SecurityIdentifier User
        {
            get { using (var identity = WindowsIdentity.GetCurrent()) return identity.User; }
        }

        private static void Verify(string path, bool directory)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new SecurityException();
            FileSystemSecurity acl = directory ? (FileSystemSecurity)Directory.GetAccessControl(path) : File.GetAccessControl(path);
            var sid = User;
            if (!acl.AreAccessRulesProtected || !sid.Equals(acl.GetOwner(typeof(SecurityIdentifier)))) throw new SecurityException();
            var rules = acl.GetAccessRules(true, true, typeof(SecurityIdentifier));
            if (rules.Count != 1 || !sid.Equals(((FileSystemAccessRule)rules[0]).IdentityReference)) throw new SecurityException();
        }

        private static void Prepare()
        {
            var folder = Folder;
            Directory.CreateDirectory(Path.GetDirectoryName(folder));
            if (!Directory.Exists(folder))
            {
                var acl = new DirectorySecurity();
                acl.SetOwner(User);
                acl.SetAccessRuleProtection(true, false);
                acl.AddAccessRule(new FileSystemAccessRule(User, FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                Directory.CreateDirectory(folder, acl);
            }
            Verify(folder, true);
        }

        public static bool Exists(string provider) { return File.Exists(FileName(provider)); }

        public static void Delete(string provider)
        {
            if (!Exists(provider)) return;
            Verify(Folder, true);
            File.Delete(FileName(provider));
        }

        public static void Save(string provider, string secret)
        {
            if (String.IsNullOrWhiteSpace(secret) || secret.Length > 2048) throw new ArgumentException();
            foreach (char c in secret) if (c < 33 || c > 126) throw new ArgumentException();
            var path = FileName(provider);
            Prepare();
            var clear = Encoding.UTF8.GetBytes(secret);
            byte[] blob;
            try { blob = ProtectedData.Protect(clear, Encoding.UTF8.GetBytes(provider), DataProtectionScope.CurrentUser); }
            finally { Array.Clear(clear, 0, clear.Length); }

            var acl = new FileSecurity();
            acl.SetOwner(User);
            acl.SetAccessRuleProtection(true, false);
            acl.AddAccessRule(new FileSystemAccessRule(User, FileSystemRights.FullControl, AccessControlType.Allow));
            var temp = Path.Combine(Folder, Path.GetRandomFileName());
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileSystemRights.Write, FileShare.None, 4096,
                    FileOptions.WriteThrough, acl)) file.Write(blob, 0, blob.Length);
                Verify(temp, false);
                if (File.Exists(path))
                {
                    Verify(path, false);
                    File.Replace(temp, path, null);
                }
                else File.Move(temp, path);
                Verify(path, false);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        public static string Read(string provider)
        {
            var path = FileName(provider);
            Verify(Folder, true);
            Verify(path, false);
            var clear = ProtectedData.Unprotect(File.ReadAllBytes(path), Encoding.UTF8.GetBytes(provider), DataProtectionScope.CurrentUser);
            try { return Encoding.UTF8.GetString(clear); }
            finally { Array.Clear(clear, 0, clear.Length); }
        }
    }
}
