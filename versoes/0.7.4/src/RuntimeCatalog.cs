using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace RadeonCity
{
    internal sealed class RuntimeRelease
    {
        internal readonly string Version;
        internal readonly Uri Url;
        internal readonly string Sha256;
        internal readonly long Size;
        internal readonly bool Embedded;

        internal RuntimeRelease(string version, Uri url, string sha256, long size, bool embedded = false)
        {
            Version = version;
            Url = url;
            Sha256 = sha256;
            Size = size;
            Embedded = embedded;
        }
    }

    internal static class RuntimeCatalog
    {
        private const string Repository = "lyrio4148-code/Sherex-AMD";
        private const int MaxMetadataChars = 256 * 1024;

        internal static string VersionFor(RuntimeVariant variant)
        {
            return variant == RuntimeVariant.RadeonCity ? Installation.Sherex2428Version : Installation.Sherex2528Version;
        }

        internal static RuntimeRelease EmbeddedFor(RuntimeVariant variant)
        {
            string version = VersionFor(variant);
            return variant == RuntimeVariant.RadeonCity
                ? new RuntimeRelease(version, AssetUrl(version), "05f36a19e908ccd51f1e7a74dc1ad8718c5f9edbe9f9f75ae8ac0ecd27687ed8", 126864276L, true)
                : new RuntimeRelease(version, AssetUrl(version), "dcb5388e2999ce4a3df2cf6da3d2ab4a8e2029ad244e8b0a176092aec5370226", 418404813L, true);
        }

        private static Uri AssetUrl(string version)
        {
            return new Uri("https://github.com/" + Repository + "/releases/download/" + version +
                "/Sherex-AMD-" + version + "-win64.zip");
        }

        internal static RuntimeRelease Resolve(RuntimeVariant variant, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            string endpoint = "https://api.github.com/repos/" + Repository + "/releases/tags/" + VersionFor(variant);
            var request = (HttpWebRequest)WebRequest.Create(endpoint);
            request.Accept = "application/vnd.github+json";
            request.UserAgent = "RadeonCity/" + Installation.Version;
            request.AllowAutoRedirect = false;
            request.Timeout = request.ReadWriteTimeout = 12000;
            try
            {
                using (cancellation.Register(request.Abort))
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                {
                    if (response.StatusCode != HttpStatusCode.OK || response.ContentLength > MaxMetadataChars)
                        throw new InvalidDataException("O GitHub retornou metadados de release inesperados.");
                    var json = new StringBuilder();
                    var buffer = new char[4096];
                    int count;
                    while ((count = reader.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        if (json.Length + count > MaxMetadataChars)
                            throw new InvalidDataException("A resposta do catálogo oficial é grande demais.");
                        json.Append(buffer, 0, count);
                    }
                    cancellation.ThrowIfCancellationRequested();
                    return Parse(json.ToString(), variant);
                }
            }
            catch (WebException ex)
            {
                cancellation.ThrowIfCancellationRequested();
                var response = ex.Response as HttpWebResponse;
                if (response != null)
                {
                    var status = response.StatusCode;
                    response.Dispose();
                    if (status == HttpStatusCode.NotFound || status == HttpStatusCode.Gone || (int)status == 451)
                        throw new InvalidDataException("A versão compatível não está disponível no GitHub.");
                }
                return EmbeddedFor(variant);
            }
            catch (InvalidDataException)
            {
                throw;
            }
            catch (IOException)
            {
                cancellation.ThrowIfCancellationRequested();
                return EmbeddedFor(variant);
            }
        }

        internal static RuntimeRelease Parse(string json, RuntimeVariant variant)
        {
            string version = VersionFor(variant);
            string name = "Sherex-AMD-" + version + "-win64.zip";
            Uri expectedUrl = AssetUrl(version);
            IDictionary<string, object> metadata;
            try
            {
                metadata = new JavaScriptSerializer { MaxJsonLength = MaxMetadataChars, RecursionLimit = 24 }
                    .DeserializeObject(json) as IDictionary<string, object>;
            }
            catch (ArgumentException)
            {
                throw new InvalidDataException("O catálogo oficial retornou dados inválidos.");
            }
            catch (InvalidOperationException)
            {
                throw new InvalidDataException("O catálogo oficial retornou dados inválidos.");
            }
            catch (FormatException)
            {
                throw new InvalidDataException("O catálogo oficial retornou dados inválidos.");
            }
            catch (OverflowException)
            {
                throw new InvalidDataException("O catálogo oficial retornou dados inválidos.");
            }
            var assets = Field(metadata, "assets") as object[];
            if (!Equals(Field(metadata, "tag_name"), version) || !Equals(Field(metadata, "draft"), false) ||
                !Equals(Field(metadata, "prerelease"), false) || assets == null)
                throw new InvalidDataException("A versão estável esperada não foi encontrada no catálogo oficial.");

            var matches = assets.OfType<IDictionary<string, object>>().Where(asset => Equals(Field(asset, "name"), name)).ToArray();
            if (matches.Length != 1)
                throw new InvalidDataException("O ZIP completo para Windows x64 não está disponível nesta release.");
            var package = matches[0];
            object length = Field(package, "size");
            long size = length is int ? (int)length : length is long ? (long)length : 0;
            string digest = Field(package, "digest") as string;
            if (!Equals(Field(package, "state"), "uploaded") || !Equals(Field(package, "browser_download_url"), expectedUrl.AbsoluteUri) ||
                size <= 0 || size > RuntimeDownload.MaxZipBytes || digest == null || digest.Length != 71 ||
                !digest.StartsWith("sha256:", StringComparison.Ordinal))
                throw new InvalidDataException("O pacote oficial não tem link e SHA-256 verificáveis.");

            return new RuntimeRelease(version, expectedUrl, RuntimeDownload.ParseHash(digest.Substring(7)), size);
        }

        private static object Field(IDictionary<string, object> objectFields, string name)
        {
            object value;
            return objectFields != null && objectFields.TryGetValue(name, out value) ? value : null;
        }
    }
}
