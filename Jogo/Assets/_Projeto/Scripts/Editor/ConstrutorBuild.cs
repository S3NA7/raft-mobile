using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Gera o APK de teste do Android (IL2CPP, ARM64) em C:\RAFT-MOBILE\Builds\jogo-teste.apk.
    ///
    /// - No editor: menu Jogo > Gerar APK de teste.
    /// - Pelo terminal: ferramentas\gerar-apk.ps1, que chama
    ///   Unity.exe -batchmode -executeMethod Jogo.Ferramentas.ConstrutorBuild.GerarApkTeste
    ///   Opções: "-desenvolvimento" (conecta no Profiler) e "-comparacaoApi vulkan|gles3"
    ///   (APK só com aquela API gráfica e sem limite de 60 fps, em jogo-comparacao-API.apk).
    ///
    /// O APK de teste é compilado com o símbolo JOGO_TESTE: o medidor de fps e o menu de
    /// depuração só existem nele. O de comparação também recebe JOGO_COMPARACAO.
    /// </summary>
    public static class ConstrutorBuild
    {
        public const string SimboloTeste = "JOGO_TESTE";
        public const string SimboloComparacao = "JOGO_COMPARACAO";
        public const string Marca = "[ConstrutorBuild]";

        /// <summary>Pasta Builds na raiz do repositório (fora do Git).</summary>
        public static string PastaBuilds => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Builds"));
        public static string CaminhoApkTeste => Path.Combine(PastaBuilds, "jogo-teste.apk");

        [MenuItem("Jogo/Gerar APK de teste", priority = 21)]
        public static void GerarApkTesteMenu()
        {
            // Trocar de plataforma faz o Unity recompilar os scripts; o build tem que esperar isso.
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                bool trocou = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                EditorUtility.DisplayDialog("Gerar APK de teste",
                    trocou ? "Troquei a plataforma para Android. Espere o Unity terminar de recompilar e clique de novo em Jogo > Gerar APK de teste."
                           : "Não consegui trocar a plataforma para Android. Confira se o Android Build Support está instalado no Unity Hub.",
                    "OK");
                return;
            }

            string caminho = Construir(desenvolvimento: false, apiComparacao: null, estresse: false);
            string texto = caminho != null
                ? $"APK gerado em:\n{caminho}\n\n{DescreverTamanho(caminho)}"
                : "O APK não foi gerado. Veja os erros no Console.";
            EditorUtility.DisplayDialog("Gerar APK de teste", texto, "OK");
            if (caminho != null) EditorUtility.RevealInFinder(caminho);
        }

        /// <summary>Chamado pelo terminal. Fecha o Unity com código 0 (deu certo) ou 1 (falhou).</summary>
        public static void GerarApkTeste()
        {
            int codigo = 1;
            try
            {
                string[] argumentos = Environment.GetCommandLineArgs();
                bool desenvolvimento = argumentos.Contains("-desenvolvimento");
                int posicao = Array.IndexOf(argumentos, "-comparacaoApi");
                string api = posicao >= 0 && posicao + 1 < argumentos.Length ? argumentos[posicao + 1] : null;
                bool estresse = argumentos.Contains("-cenaEstresse");
                bool prototipo = argumentos.Contains("-prototipoE1c");
                int posIlha = Array.IndexOf(argumentos, "-estresseIlha");
                string ilha = posIlha >= 0 && posIlha + 1 < argumentos.Length ? argumentos[posIlha + 1] : null;
                int posNavio = Array.IndexOf(argumentos, "-estresseNavio");
                int tierNavio = 0;
                if (posNavio >= 0 && (posNavio + 1 >= argumentos.Length ||
                    !int.TryParse(argumentos[posNavio + 1], out tierNavio) || (tierNavio != 1 && tierNavio != 2)))
                    throw new ArgumentException("-estresseNavio exige o tier 1 ou 2.");
                if (tierNavio > 0 && (prototipo || posIlha >= 0))
                    throw new ArgumentException("Use -estresseNavio separado de -prototipoE1c e -estresseIlha.");
                bool casa = argumentos.Contains("-estresseCasa");
                if (casa && (prototipo || posIlha >= 0))
                    throw new ArgumentException("Use -estresseCasa sozinho ou com -estresseNavio.");
                codigo = Construir(desenvolvimento, api, estresse || prototipo || ilha != null || tierNavio > 0 || casa,
                    prototipo, ilha, tierNavio, casa) != null ? 0 : 1;
            }
            catch (Exception erro)
            {
                Debug.LogError($"{Marca} ERRO: o build parou com uma exceção: {erro}");
            }
            if (Application.isBatchMode) EditorApplication.Exit(codigo);
        }

        /// <summary>Ilha de teste aditiva do protótipo E1c (montada por MontarPrototipoE1c).</summary>
        private const string CenaIlhaTeste = "Assets/_Projeto/Cenas/IlhaTeste.unity";

        /// <summary>Gera o APK. Devolve o caminho do APK pronto, ou null se falhou.</summary>
        private static string Construir(bool desenvolvimento, string apiComparacao, bool estresse, bool prototipo = false, string estresseIlha = null, int estresseNavio = 0, bool estresseCasa = false)
        {
            // No terminal, o "-buildTarget Android" já abre o Unity no Android. Trocar aqui não daria
            // tempo de recompilar os scripts antes do build.
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                Debug.LogError($"{Marca} ERRO: a plataforma ativa não é Android. Pelo terminal, use -buildTarget Android.");
                return null;
            }

            GraphicsDeviceType apiUnica = GraphicsDeviceType.Null;
            if (apiComparacao != null)
            {
                if (apiComparacao == "vulkan") apiUnica = GraphicsDeviceType.Vulkan;
                else if (apiComparacao == "gles3") apiUnica = GraphicsDeviceType.OpenGLES3;
                else
                {
                    Debug.LogError($"{Marca} ERRO: -comparacaoApi aceita só vulkan ou gles3 (veio \"{apiComparacao}\").");
                    return null;
                }
            }

            MontarCena.PrepararAndroid();
            EditorUserBuildSettings.buildAppBundle = false;               // APK para instalar direto; o AAB da loja fica para a C12
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false; // gerar o APK, não um projeto do Android Studio

            // APK de estresse: só a cena de estresse (C0-07), que não usa o save do jogador.
            // APK do protótipo E1c (GDD v1.1): cena de estresse + a ilha de teste carregada como cena aditiva.
            // APK de estresse de ilha (E8+): cena de estresse + a cena aditiva do bioma, que a CenaEstresse traz e
            // onde põe o jogador (Qualidade/EstresseIlha, símbolo ESTRESSE_ILHA_<BIOMA>).
            string cenaIlhaEstresse = null;
            if (!string.IsNullOrEmpty(estresseIlha))
            {
                var bioma = AssetDatabase.LoadAssetAtPath<Jogo.Mundo.BiomaDefinicao>($"Assets/_Projeto/Resources/Biomas/{estresseIlha}.asset");
                if (bioma == null || string.IsNullOrEmpty(bioma.nomeCena))
                {
                    Debug.LogError($"{Marca} ERRO: não achei o bioma {estresseIlha} (Resources/Biomas) ou ele não tem cena.");
                    return null;
                }
                cenaIlhaEstresse = $"Assets/_Projeto/Cenas/{bioma.nomeCena}.unity";
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(cenaIlhaEstresse) == null)
                {
                    Debug.LogError($"{Marca} ERRO: falta a cena {cenaIlhaEstresse} (rode o montador da ilha).");
                    return null;
                }
                // Qualidade/EstresseIlha só conhece estes (um #if por bioma).
                if (estresseIlha != "caverna" && estresseIlha != "savana" && estresseIlha != "pirata" && estresseIlha != "vulcao")
                {
                    Debug.LogError($"{Marca} ERRO: EstresseIlha ainda não tem o bioma {estresseIlha} (acrescente o #elif ESTRESSE_ILHA_{estresseIlha.ToUpperInvariant()}).");
                    return null;
                }
            }
            string[] cenas = cenaIlhaEstresse != null
                ? new[] { MontarCenaEstresse.CaminhoCena, cenaIlhaEstresse }
                : prototipo
                ? new[] { MontarCenaEstresse.CaminhoCena, CenaIlhaTeste }
                : estresse
                ? new[] { MontarCenaEstresse.CaminhoCena }
                : EditorBuildSettings.scenes.Where(c => c.enabled).Select(c => c.path).ToArray();
            if (prototipo && AssetDatabase.LoadAssetAtPath<SceneAsset>(CenaIlhaTeste) == null)
            {
                Debug.LogError($"{Marca} ERRO: falta a cena {CenaIlhaTeste}. Rode antes Jogo.Ferramentas.MontarPrototipoE1c.Montar.");
                return null;
            }
            if (cenas.Length == 0)
            {
                Debug.LogError($"{Marca} ERRO: nenhuma cena marcada em File > Build Profiles.");
                return null;
            }
            if (estresse && AssetDatabase.LoadAssetAtPath<SceneAsset>(MontarCenaEstresse.CaminhoCena) == null)
            {
                Debug.LogError($"{Marca} ERRO: falta a cena de estresse. Rode antes Jogo > Montar cena de estresse.");
                return null;
            }

            string nome = prototipo ? "jogo-prototipo" : cenaIlhaEstresse != null ? "jogo-estresse-" + estresseIlha : estresse ? "jogo-estresse" : (apiComparacao != null ? "jogo-comparacao" : "jogo-teste");
            if (estresseNavio > 0) nome = "jogo-estresse-navio-t" + estresseNavio;
            if (estresseCasa) nome = estresseNavio > 0 ? nome + "-casa" : "jogo-estresse-casa";
            if (apiComparacao != null) nome += "-" + apiComparacao;
            string final = Path.Combine(PastaBuilds, nome + ".apk");
            // Gera num arquivo temporário; o APK oficial só é trocado se o build der certo.
            Directory.CreateDirectory(PastaBuilds);
            string temporario = Path.Combine(PastaBuilds, nome + ".novo.apk");
            if (File.Exists(temporario)) File.Delete(temporario);

            BuildOptions opcoes = BuildOptions.None;
            if (desenvolvimento) opcoes |= BuildOptions.Development | BuildOptions.ConnectWithProfiler;
            var listaSimbolos = new System.Collections.Generic.List<string> { SimboloTeste };
            if (apiComparacao != null) listaSimbolos.Add(SimboloComparacao);
            if (prototipo) listaSimbolos.Add("PROTOTIPO_E1C"); // independente da comparação de API
            if (cenaIlhaEstresse != null) listaSimbolos.Add("ESTRESSE_ILHA_" + estresseIlha.ToUpperInvariant());
            if (estresseNavio > 0)
            {
                listaSimbolos.Add("ESTRESSE_NAVIO");
                listaSimbolos.Add("ESTRESSE_NAVIO_T" + estresseNavio);
            }
            if (estresseCasa) listaSimbolos.Add("ESTRESSE_CASA");
            string[] simbolos = listaSimbolos.ToArray();

            var configuracao = new BuildPlayerOptions
            {
                scenes = cenas,
                locationPathName = temporario,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = opcoes,
                extraScriptingDefines = simbolos,
            };

            // APK de comparação: só a API pedida. As APIs do projeto voltam como estavam no fim.
            bool apisAutomaticas = PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android);
            GraphicsDeviceType[] apisAntes = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
            BuildReport relatorio;
            try
            {
                if (apiUnica != GraphicsDeviceType.Null)
                {
                    PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
                    PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { apiUnica });
                }
                Debug.Log($"{Marca} Gerando {nome}.apk ({(desenvolvimento ? "desenvolvimento" : "normal")}, " +
                          $"API {string.Join("/", PlayerSettings.GetGraphicsAPIs(BuildTarget.Android))}) com as cenas: {string.Join(", ", cenas)}");
                relatorio = BuildPipeline.BuildPlayer(configuracao);
            }
            finally
            {
                if (apiUnica != GraphicsDeviceType.Null)
                {
                    PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, apisAntes);
                    PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, apisAutomaticas);
                }
            }

            bool apkOk = File.Exists(temporario) && new FileInfo(temporario).Length > 0;
            if (relatorio.summary.result == BuildResult.Succeeded && !apkOk)
            {
                Debug.Log($"{Marca} ERRO: o Unity disse que deu certo, mas o APK não foi criado em {temporario}.");
            }
            bool deuCerto = relatorio.summary.result == BuildResult.Succeeded && apkOk;
            if (deuCerto)
            {
                if (File.Exists(final)) File.Delete(final);
                File.Move(temporario, final);
            }
            Relatar(relatorio, apkOk, final);
            return deuCerto ? final : null;
        }

        /// <summary>Escreve no log um resumo que o gerar-apk.ps1 lê (linhas com a marca [ConstrutorBuild]).</summary>
        private static void Relatar(BuildReport relatorio, bool apkOk, string final)
        {
            BuildSummary resumo = relatorio.summary;
            string resultado = resumo.result == BuildResult.Succeeded && !apkOk ? "SemApk" : resumo.result.ToString();
            foreach (BuildStep passo in relatorio.steps)
            {
                foreach (BuildStepMessage mensagem in passo.messages)
                {
                    if (mensagem.type == LogType.Error || mensagem.type == LogType.Exception)
                    {
                        Debug.Log($"{Marca} ERRO: {mensagem.content}");
                    }
                }
            }
            string tamanho = apkOk && resumo.result == BuildResult.Succeeded ? DescreverTamanho(final) : "sem APK";
            Debug.Log($"{Marca} Resultado: {resultado} · {tamanho} · " +
                      $"{resumo.totalTime.TotalSeconds:0} s · {resumo.totalErrors} erros · {resumo.totalWarnings} avisos · {final}");
        }

        private static string DescreverTamanho(string caminho)
        {
            long bytes = File.Exists(caminho) ? new FileInfo(caminho).Length : 0;
            return $"{bytes / (1024f * 1024f):0.0} MB";
        }
    }
}
