using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace RadeonCity
{
    internal static class Runtime2528Tests
    {
        internal static void Verify(string root)
        {
            string digest = new String('a', 64);
            string github = "https://github.com/lyrio4148-code/Sherex-AMD/releases/download/";
            string newer = Installation.Sherex2528Version;
            string older = Installation.Sherex2428Version;
            string official = Metadata(newer, github, digest);
            string city = Metadata(older, github, digest);

            var release = RuntimeCatalog.Parse(official, RuntimeVariant.Official);
            Require(release.Version == newer && release.Sha256 == digest && release.Size == 418404813L &&
                release.Url.AbsoluteUri.EndsWith("/Sherex-AMD-2.5.28-win64.zip", StringComparison.Ordinal), "Catálogo oficial 2.5.28.");
            Require(RuntimeCatalog.Parse(city, RuntimeVariant.RadeonCity).Version == older, "Catálogo do motor Radeon City.");
            MustReject(() => RuntimeCatalog.Parse(official, RuntimeVariant.RadeonCity));
            MustReject(() => RuntimeCatalog.Parse(official.Replace(github, "https://exemplo.test/"), RuntimeVariant.Official));
            MustReject(() => RuntimeCatalog.Parse(official.Replace("sha256:", "md5:"), RuntimeVariant.Official));
            MustReject(() => RuntimeCatalog.Parse(official.Replace("\"draft\":false", "\"draft\":true"), RuntimeVariant.Official));
            MustReject(() => RuntimeCatalog.Parse(official.Replace("-win64.zip", "-update.zip"), RuntimeVariant.Official));
            MustReject(() => RuntimeCatalog.Parse(official.Replace("418404813", "\"999999999999999999999\""), RuntimeVariant.Official));
            MustReject(() => RuntimeCatalog.Parse(official.Replace("418404813", "1073741825"), RuntimeVariant.Official));
            Require(RuntimeCatalog.EmbeddedFor(RuntimeVariant.Official).Embedded &&
                RuntimeCatalog.EmbeddedFor(RuntimeVariant.RadeonCity).Version == older, "Catálogo embarcado por motor.");

            string runtime = Directory.CreateDirectory(Path.Combine(root, "sherex fixture 2.5.28")).FullName;
            string game = Directory.CreateDirectory(Path.Combine(root, "game fixture 2.5.28")).FullName;
            File.WriteAllText(Path.Combine(runtime, Installation.RuntimeFile), "VODKA-BUILD-ID:" + Installation.Sherex2528Build + ";");
            Directory.CreateDirectory(Path.Combine(runtime, "shader-replace-amd-wide"));
            File.WriteAllText(Path.Combine(game, Installation.GameFile), "fixture");
            Require(Installation.FindSherexVersion(runtime) == newer, "Identificação do build oficial 2.5.28.");
            Require(LaunchPlan.ValidateSherex(runtime, RuntimeVariant.Official, true, null) != null, "D3D12 precisa ser verificado.");
            Touch(runtime, "D3D12", "D3D12Core.dll");
            Touch(runtime, "fsr", "amd_fidelityfx_loader_dx12.dll");
            Touch(runtime, "fsr", "amd_fidelityfx_upscaler_dx12.dll");
            Require(LaunchPlan.ValidateSherex(runtime, RuntimeVariant.Official, true, null) == null, "Pacote oficial compatível.");
            Require(LaunchPlan.ValidateSherex(runtime, RuntimeVariant.RadeonCity, true, null).Contains("Sherex oficial"),
                "A versão nova deve indicar o motor correto.");
            var hardware = new RadeonHardware("RX 7600", 8UL << 30, 0x7480);
            var preferences = new Preferences { Game = game, Sherex = runtime, RuntimeVariant = (int)RuntimeVariant.Official, Limit = true };
            var graphics = GraphicsOptions.FromPreset(Preset.All[Preset.City30Index]);
            graphics.Resolution = "1920x1080";
            graphics.Upscaler = "fsr";
            graphics.FsrVersion = "4";
            graphics.Scale = "0.77";
            graphics.DrawPercent = graphics.CrowdPercent = graphics.TrafficPercent = 75;
            graphics.Generation = "off";
            graphics.TextureLevelsDown = 1;
            graphics.VramProtection = "cenas";
            graphics.PreferNearTextures = true;

            var plan = LaunchPlan.Create(new Installation(hardware), graphics, preferences, hardware);
            var env = plan.EnvironmentVariables;
            Require(!env.ContainsKey("SHEREX_PROFILE") && !env.ContainsKey("LARP_CARD_TIMES"),
                "O perfil padrão do Sherex e a medição sem timestamps são a escolha inicial.");
            Require(plan.Arguments.Contains("--stream-budget 2800") && plan.Arguments.Contains("--card-budget 6500") &&
                env["LARP_CARD_HEADROOM_MB"] == "640" && env["LARP_POOL_LIMIT"] == "cenas" &&
                env["LARP_RC_NEAR_TEXTURES"] == "1", "Parâmetros do modo oficial na RX 7600.");
            Require(env["LARP_FRAME_RATE"] == "30" && env["LARP_FRAME_GENERATION"] == "0" && env["LARP_RT"] == "hardware" &&
                env["LARP_DRAW_SCALE"] == "0.75" && env["LARP_CROWD_DENSITY"] == "0.75" && env["LARP_TRAFFIC_DENSITY"] == "0.75" &&
                env["LARP_RESOLUTION"] == "1920x1080" && env["LARP_UPSCALER_SCALE"] == "0.77" &&
                env["LARP_FSR_VERSION"] == "4", "Preset de referência preservado.");
            preferences.SherexCustomProfile = true;
            var captured = LaunchPlan.Create(new Installation(hardware), graphics, preferences, hardware, profileGpu: true);
            Require(captured.EnvironmentVariables["SHEREX_PROFILE"] == "custom" &&
                captured.EnvironmentVariables["LARP_CARD_TIMES"] == "1" &&
                captured.EnvironmentVariables["LARP_UPSCALER_SCALE"] == "0.77",
                "O perfil personalizado e a captura precisam ser opções independentes da escala no Sherex 2.5.28.");
            preferences.SherexCustomProfile = false;
            graphics.VramProtection = "off";
            graphics.PreferNearTextures = false;
            env = LaunchPlan.Create(new Installation(hardware), graphics, preferences, hardware).EnvironmentVariables;
            Require(!env.ContainsKey("LARP_CARD_HEADROOM_MB") && !env.ContainsKey("LARP_POOL_LIMIT") &&
                env["LARP_RC_NEAR_TEXTURES"] == "0", "Respeito ao desativar a proteção ou as texturas próximas.");
            using (var editor = new GraphicsForm(graphics, RuntimeVariant.Official, sherexNearTextures: true))
            {
                var fields = editor.Controls.Cast<Control>().SelectMany(Descendants);
                Require(fields.OfType<ComboBox>().Single(field => field.AccessibleName == "Texturas perto da câmera").Enabled,
                    "Opção de textura próxima disponível na versão oficial compatível.");
            }
            TestManagedRuntime(root, runtime);
            TestFirstRunSetup(root);
            Console.WriteLine("Sherex 2.5.28: catálogo, assinatura de build, SDK, proteção de VRAM e preset verificados.");
        }

        private static void TestFirstRunSetup(string root)
        {
            var app = Directory.CreateDirectory(Path.Combine(root, "portable launcher fixture")).FullName;
            using (var setup = new RuntimeDownloadForm(RuntimeVariant.Official, true, app))
            {
                setup.Show();
                Require(setup.AcceptButton is Button && ((Button)setup.AcceptButton).Text == "&Baixar e instalar",
                    "A primeira instalação deve destacar o download oficial.");
                var children = Descendants(setup).ToArray();
                Require(children.OfType<TextBox>().All(field => !field.Visible) &&
                    children.OfType<Label>().Single(field => field.AccessibleName == "Status do download").Text.Contains("2.5.28"),
                    "A instalação direta deve usar a versão conhecida sem solicitar URL e SHA.");
            }
            Touch(app, "RUNTIME", "Sherex-AMD-2.4.28-win64.zip");
            using (var setup = new RuntimeDownloadForm(RuntimeVariant.Official, true, app))
                Require(((Button)setup.AcceptButton).Text == "&Baixar e instalar",
                    "O ZIP da outra variante não deve ser oferecido como pacote local.");
            Touch(app, "RUNTIME", "Sherex-AMD-2.5.28-win64.zip");
            using (var setup = new RuntimeDownloadForm(RuntimeVariant.Official, true, app))
                Require(((Button)setup.AcceptButton).Text == "&Instalar ZIP local",
                    "A primeira instalação deve reconhecer o ZIP oficial ao lado do launcher.");
        }

        private static void TestManagedRuntime(string root, string manual)
        {
            string storage = Path.Combine(root, "RuntimePackages fixture");
            string staging = Path.Combine(storage, "preparando-" + Guid.NewGuid().ToString("N"));
            CreateRuntime(staging, Installation.Sherex2528Build);
            string incompatible = Path.Combine(storage, "runtime-" + Guid.NewGuid().ToString("N"));
            CreateRuntime(incompatible, Installation.OfficialBuild);
            Require(Installation.ResolveRuntimeDirectory(null, RuntimeVariant.Official, storage) == null,
                "O auto-reconhecimento não pode ativar um pacote incompleto ou de outra release.");

            string folder = Path.Combine(storage, "runtime-" + Guid.NewGuid().ToString("N"));
            string managed = Path.Combine(folder, "Sherex-AMD-2.5.28");
            CreateRuntime(managed, Installation.Sherex2528Build);
            Require(Installation.ResolveRuntimeDirectory(null, RuntimeVariant.Official, storage) == managed &&
                Installation.ResolveRuntimeDirectory(incompatible, RuntimeVariant.RadeonCity, storage) == null,
                "Cada motor precisa recuperar somente a instalação gerenciada compatível.");
            Require(Installation.ResolveRuntimeDirectory(manual, RuntimeVariant.Official, storage) == manual,
                "Uma pasta manual válida deve ter prioridade.");
            File.Delete(Path.Combine(managed, "D3D12", "D3D12Core.dll"));
            Require(Installation.ResolveRuntimeDirectory(null, RuntimeVariant.Official, storage) == null,
                "Um runtime com SDK removido não deve ser selecionado de novo.");
        }

        private static void CreateRuntime(string folder, string build)
        {
            Directory.CreateDirectory(Path.Combine(folder, "shader-replace-amd-wide"));
            File.WriteAllText(Path.Combine(folder, Installation.RuntimeFile), "VODKA-BUILD-ID:" + build + ";");
            Touch(folder, "D3D12", "D3D12Core.dll");
        }

        private static System.Collections.Generic.IEnumerable<Control> Descendants(Control parent)
        {
            yield return parent;
            foreach (Control child in parent.Controls)
                foreach (var entry in Descendants(child)) yield return entry;
        }

        private static string Metadata(string version, string github, string digest)
        {
            string name = "Sherex-AMD-" + version + "-win64.zip";
            return new JavaScriptSerializer().Serialize(new {
                tag_name = version, draft = false, prerelease = false,
                assets = new[] { new {
                    name, state = "uploaded", size = 418404813L, digest = "sha256:" + digest,
                    browser_download_url = github + version + "/" + name
                } }
            });
        }

        private static void Touch(string root, string directory, string name)
        {
            var folder = Directory.CreateDirectory(Path.Combine(root, directory));
            File.WriteAllText(Path.Combine(folder.FullName, name), "fixture");
        }

        private static void MustReject(Action parser)
        {
            try { parser(); }
            catch (InvalidDataException) { return; }
            throw new Exception("O catálogo aceitou um pacote que devia rejeitar.");
        }

        private static void Require(bool accepted, string reason)
        {
            if (!accepted) throw new Exception(reason);
        }
    }
}
