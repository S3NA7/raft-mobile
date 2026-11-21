using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Gera o APK de teste do Android (IL2CPP, ARM64) em C:\RAFT-MOBILE\Builds\jogo-teste.apk.
    ///
    /// - No editor: menu Jogo > Gerar APK de teste.
    /// - Pelo terminal: ferramentas\gerar-apk.ps1, que chama
    ///   Unity.exe -batchmode -executeMethod Jogo.Ferramentas.ConstrutorBuild.GerarApkTeste
    ///   (com "-desenvolvimento" gera um build que conecta no Profiler).
    ///
    /// O APK de teste é compilado com o símbolo JOGO_TESTE: o medidor de fps e o menu de
    /// depuração só existem nele.
    /// </summary>
    public static class ConstrutorBuild
    {
        public const string SimboloTeste = "JOGO_TESTE";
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

            BuildReport relatorio = Construir(desenvolvimento: false);
            bool deuCerto = relatorio != null && relatorio.summary.result == BuildResult.Succeeded;
            string texto = deuCerto
                ? $"APK gerado em:\n{CaminhoApkTeste}\n\n{DescreverTamanho(relatorio)}"
                : "O APK não foi gerado. Veja os erros no Console.";
            EditorUtility.DisplayDialog("Gerar APK de teste", texto, "OK");
            if (deuCerto) EditorUtility.RevealInFinder(CaminhoApkTeste);
        }

        /// <summary>Chamado pelo terminal. Fecha o Unity com código 0 (deu certo) ou 1 (falhou).</summary>
        public static void GerarApkTeste()
        {
            int codigo = 1;
            try
            {
                bool desenvolvimento = Environment.GetCommandLineArgs().Contains("-desenvolvimento");
                BuildReport relatorio = Construir(desenvolvimento);
                codigo = relatorio != null && relatorio.summary.result == BuildResult.Succeeded ? 0 : 1;
            }
            catch (Exception erro)
            {
                Debug.LogError($"{Marca} ERRO: o build parou com uma exceção: {erro}");
            }
            if (Application.isBatchMode) EditorApplication.Exit(codigo);
        }

        private static BuildReport Construir(bool desenvolvimento)
        {
            // No terminal, o "-buildTarget Android" já abre o Unity no Android. Trocar aqui não daria
            // tempo de recompilar os scripts antes do build.
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                Debug.LogError($"{Marca} ERRO: a plataforma ativa não é Android. Pelo terminal, use -buildTarget Android.");
                return null;
            }
            MontarCena.PrepararAndroid();
            EditorUserBuildSettings.buildAppBundle = false;               // APK para instalar direto; o AAB da loja fica para a C12
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false; // gerar o APK, não um projeto do Android Studio

            string[] cenas = EditorBuildSettings.scenes.Where(c => c.enabled).Select(c => c.path).ToArray();
            if (cenas.Length == 0)
            {
                Debug.LogError($"{Marca} ERRO: nenhuma cena marcada em File > Build Profiles.");
                return null;
            }

            // Gera num arquivo temporário; o APK oficial só é trocado se o build der certo.
            Directory.CreateDirectory(PastaBuilds);
            string temporario = Path.Combine(PastaBuilds, "jogo-teste.novo.apk");
            if (File.Exists(temporario)) File.Delete(temporario);

            BuildOptions opcoes = BuildOptions.None;
            if (desenvolvimento) opcoes |= BuildOptions.Development | BuildOptions.ConnectWithProfiler;

            var configuracao = new BuildPlayerOptions
            {
                scenes = cenas,
                locationPathName = temporario,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = opcoes,
                extraScriptingDefines = new[] { SimboloTeste },
            };

            Debug.Log($"{Marca} Gerando APK de teste ({(desenvolvimento ? "desenvolvimento" : "normal")}) com as cenas: {string.Join(", ", cenas)}");
            BuildReport relatorio = BuildPipeline.BuildPlayer(configuracao);
            bool apkOk = File.Exists(temporario) && new FileInfo(temporario).Length > 0;
            if (relatorio.summary.result == BuildResult.Succeeded && !apkOk)
            {
                Debug.Log($"{Marca} ERRO: o Unity disse que deu certo, mas o APK não foi criado em {temporario}.");
            }
            if (relatorio.summary.result == BuildResult.Succeeded && apkOk)
            {
                if (File.Exists(CaminhoApkTeste)) File.Delete(CaminhoApkTeste);
                File.Move(temporario, CaminhoApkTeste);
            }
            Relatar(relatorio, apkOk);
            return apkOk ? relatorio : null;
        }

        /// <summary>Escreve no log um resumo que o gerar-apk.ps1 lê (linhas com a marca [ConstrutorBuild]).</summary>
        private static void Relatar(BuildReport relatorio, bool apkOk)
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
            string tamanho = apkOk ? DescreverTamanho(relatorio) : "sem APK";
            Debug.Log($"{Marca} Resultado: {resultado} · {tamanho} · " +
                      $"{resumo.totalTime.TotalSeconds:0} s · {resumo.totalErrors} erros · {resumo.totalWarnings} avisos · {CaminhoApkTeste}");
        }

        private static string DescreverTamanho(BuildReport relatorio)
        {
            // O tamanho do relatório às vezes vem zerado no Android: usa o arquivo de verdade.
            long bytes = File.Exists(CaminhoApkTeste) ? new FileInfo(CaminhoApkTeste).Length : (long)relatorio.summary.totalSize;
            return $"{bytes / (1024f * 1024f):0.0} MB";
        }
    }
}
