using System.IO;
using Jogo.Qualidade;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Monta os perfis de qualidade Baixo, Médio e Alto da seção 3 do plano (um asset do URP para
    /// cada), troca os níveis de qualidade do projeto por esses três (Alto é o padrão), liga o
    /// Optimized Frame Pacing do Android e cria o Resources/ConfiguracaoQualidade.
    ///
    /// - No editor: menu Jogo > Configurar perfis de qualidade (60 fps).
    /// - Pelo terminal: Unity.exe -batchmode -quit -executeMethod Jogo.Ferramentas.ConfigurarQualidade.Configurar
    /// Pode rodar quantas vezes quiser: só atualiza o que já existe.
    /// </summary>
    public static class ConfigurarQualidade
    {
        private const string Pasta = "Assets/_Projeto/Configuracoes/Qualidade";
        private const string ModeloUrp = "Assets/Settings/Mobile_RPAsset.asset";
        private const string RendererCelular = "Assets/Settings/Mobile_Renderer.asset";
        private const string CaminhoConfiguracao = "Assets/_Projeto/Resources/ConfiguracaoQualidade.asset";
        private const string Marca = "[ConfigurarQualidade]";

        /// <summary>Um perfil da tabela da seção 3 do plano.</summary>
        private struct Perfil
        {
            public string nome;
            public float escala;          // resolução de render (fração da tela)
            public bool sombras;
            public bool sombrasSuaves;
            public float distanciaSombra; // metros
            public int resolucaoSombra;
            public int msaa;              // 1 = desligado
            public bool hdr;
            public int luzesExtras;       // lanternas por objeto (0 = só brilho falso)
            public float distanciaDetalhe; // LOD bias: maior = detalhe até mais longe
            public bool refracao;         // M1-12: textura opaca da câmera em meia resolução (refração da água)
        }

        private static readonly Perfil[] Perfis =
        {
            new Perfil { nome = "Baixo", escala = 0.75f, sombras = false, sombrasSuaves = false, distanciaSombra = 0f,
                         resolucaoSombra = 512, msaa = 1, hdr = false, luzesExtras = 0, distanciaDetalhe = 0.7f },
            new Perfil { nome = "Medio", escala = 0.85f, sombras = true, sombrasSuaves = false, distanciaSombra = 20f,
                         resolucaoSombra = 1024, msaa = 1, hdr = false, luzesExtras = 0, distanciaDetalhe = 1f },
            new Perfil { nome = "Alto", escala = 1f, sombras = true, sombrasSuaves = true, distanciaSombra = 30f,
                         resolucaoSombra = 2048, msaa = 2, hdr = true, luzesExtras = 4, distanciaDetalhe = 1.5f, refracao = true },
        };

        /// <summary>Índice do perfil Alto (o padrão no Android e no editor).</summary>
        public const int IndiceAlto = 2;

        [MenuItem("Jogo/Configurar perfis de qualidade (60 fps)", priority = 22)]
        public static void ConfigurarMenu()
        {
            Configurar();
            EditorUtility.DisplayDialog("Perfis de qualidade",
                "Pronto: perfis Baixo, Médio e Alto criados em " + Pasta + ", Alto como padrão, Optimized Frame Pacing ligado.", "OK");
        }

        public static void Configurar()
        {
            GarantirPasta(Pasta);
            var urps = new UniversalRenderPipelineAsset[Perfis.Length];
            for (int i = 0; i < Perfis.Length; i++) urps[i] = CriarOuAtualizarUrp(Perfis[i]);

            AtualizarNiveis(urps);
            GraphicsSettings.defaultRenderPipeline = urps[IndiceAlto];
            PlayerSettings.Android.optimizedFramePacing = true;
            PlayerSettings.enableFrameTimingStats = true; // tempos de CPU e GPU para a qualidade automática (C0-06)
            CriarConfiguracaoSeFaltar();
            RemoverAssetsDoModelo();
            IncluirShadersDaAgua();

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Perfis Baixo/Medio/Alto prontos; Alto é o padrão; Optimized Frame Pacing e Frame Timing Stats ligados.");
        }

        /// <summary>
        /// M1-12: o EmbaixoDagua acha os shaders da linha d'água e do fundo submerso por Shader.Find; no celular eles só
        /// existem no build se estiverem em "Always Included Shaders".
        /// </summary>
        private static void IncluirShadersDaAgua()
        {
            var config = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            SerializedProperty lista = config.FindProperty("m_AlwaysIncludedShaders");
            foreach (string nome in new[] { "Jogo/FundoSubmerso", "Jogo/LinhaDagua", "Jogo/GotasLente", "Jogo/FeixesSubmersos", "Jogo/PoeiraSubmersa" })
            {
                Shader shader = Shader.Find(nome);
                if (shader == null) throw new System.InvalidOperationException("Shader não encontrado: " + nome);
                bool tem = false;
                for (int i = 0; i < lista.arraySize; i++)
                    if (lista.GetArrayElementAtIndex(i).objectReferenceValue == shader) tem = true;
                if (tem) continue;
                lista.InsertArrayElementAtIndex(lista.arraySize);
                lista.GetArrayElementAtIndex(lista.arraySize - 1).objectReferenceValue = shader;
            }
            config.ApplyModifiedPropertiesWithoutUndo();
        }

        private static UniversalRenderPipelineAsset CriarOuAtualizarUrp(Perfil perfil)
        {
            string caminho = $"{Pasta}/URP_{perfil.nome}.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(caminho);
            if (urp == null)
            {
                // Parte do asset "Mobile" do modelo da Unity (já ajustado para celular); sem ele, cria do zero.
                if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(ModeloUrp) != null && AssetDatabase.CopyAsset(ModeloUrp, caminho))
                {
                    urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(caminho);
                }
                else
                {
                    var renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererCelular);
                    urp = UniversalRenderPipelineAsset.Create(renderer);
                    AssetDatabase.CreateAsset(urp, caminho);
                }
            }

            var dados = new SerializedObject(urp);
            dados.FindProperty("m_RenderScale").floatValue = perfil.escala;
            dados.FindProperty("m_MainLightShadowsSupported").boolValue = perfil.sombras;
            dados.FindProperty("m_SoftShadowsSupported").boolValue = perfil.sombrasSuaves;
            dados.FindProperty("m_SoftShadowQuality").intValue = 1; // suave barata (celular)
            dados.FindProperty("m_ShadowDistance").floatValue = perfil.distanciaSombra;
            // M1-08: no Alto (com sombras suaves) 2 cascatas, a 1ª nos primeiros ~20 m; bias contra o serrilhado na areia.
            bool duasCascatas = perfil.sombrasSuaves && perfil.distanciaSombra > 20f;
            dados.FindProperty("m_ShadowCascadeCount").intValue = duasCascatas ? 2 : 1;
            if (duasCascatas) dados.FindProperty("m_Cascade2Split").floatValue = 20f / perfil.distanciaSombra;
            dados.FindProperty("m_ShadowDepthBias").floatValue = 1f;
            dados.FindProperty("m_ShadowNormalBias").floatValue = perfil.sombrasSuaves ? 1.75f : 1.5f;
            dados.FindProperty("m_MainLightShadowmapResolution").intValue = perfil.resolucaoSombra;
            dados.FindProperty("m_MSAA").intValue = perfil.msaa;
            dados.FindProperty("m_SupportsHDR").boolValue = perfil.hdr;
            dados.FindProperty("m_RequireOpaqueTexture").boolValue = perfil.refracao;
            dados.FindProperty("m_OpaqueDownsampling").intValue = perfil.refracao ? 1 : 0; // 1 = 2x bilinear (meia resolução)
            // 0 = sem luzes extras em tempo real (só brilho falso); 1 = por pixel.
            dados.FindProperty("m_AdditionalLightsRenderingMode").intValue = perfil.luzesExtras > 0 ? 1 : 0;
            dados.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = perfil.luzesExtras;
            dados.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
            dados.FindProperty("m_UseSRPBatcher").boolValue = true;
            dados.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            return urp;
        }

        /// <summary>Deixa exatamente três níveis de qualidade (Baixo, Medio, Alto), com Alto como padrão.</summary>
        private static void AtualizarNiveis(UniversalRenderPipelineAsset[] urps)
        {
            Object configuracoes = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
            var dados = new SerializedObject(configuracoes);
            SerializedProperty niveis = dados.FindProperty("m_QualitySettings");

            while (niveis.arraySize < Perfis.Length) niveis.InsertArrayElementAtIndex(niveis.arraySize - 1);
            while (niveis.arraySize > Perfis.Length) niveis.DeleteArrayElementAtIndex(niveis.arraySize - 1);

            for (int i = 0; i < Perfis.Length; i++)
            {
                SerializedProperty nivel = niveis.GetArrayElementAtIndex(i);
                nivel.FindPropertyRelative("name").stringValue = Perfis[i].nome;
                nivel.FindPropertyRelative("customRenderPipeline").objectReferenceValue = urps[i];
                nivel.FindPropertyRelative("vSyncCount").intValue = 0;  // o ritmo é do targetFrameRate + Frame Pacing
                nivel.FindPropertyRelative("antiAliasing").intValue = 0; // o MSAA fica no asset do URP
                nivel.FindPropertyRelative("lodBias").floatValue = Perfis[i].distanciaDetalhe;
                nivel.FindPropertyRelative("maximumLODLevel").intValue = 0;
                nivel.FindPropertyRelative("realtimeReflectionProbes").boolValue = false;
                nivel.FindPropertyRelative("excludedTargetPlatforms").arraySize = 0; // todos valem no Android
            }

            // Nível padrão por plataforma (mapa "plataforma -> índice").
            SerializedProperty padroes = dados.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; i < padroes.arraySize; i++)
            {
                SerializedProperty par = padroes.GetArrayElementAtIndex(i);
                par.FindPropertyRelative("second").intValue = IndiceAlto;
            }
            dados.FindProperty("m_CurrentQuality").intValue = IndiceAlto;
            dados.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(configuracoes);
        }

        /// <summary>Cria a pasta (e as de cima) pelo AssetDatabase, para o Unity já enxergar.</summary>
        private static void GarantirPasta(string pasta)
        {
            if (AssetDatabase.IsValidFolder(pasta)) return;
            string pai = Path.GetDirectoryName(pasta).Replace('\\', '/');
            GarantirPasta(pai);
            AssetDatabase.CreateFolder(pai, Path.GetFileName(pasta));
        }

        private static void CriarConfiguracaoSeFaltar()
        {
            if (AssetDatabase.LoadAssetAtPath<ConfiguracaoQualidade>(CaminhoConfiguracao) != null) return;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<ConfiguracaoQualidade>(), CaminhoConfiguracao);
        }

        /// <summary>Apaga os assets do URP que vieram com o modelo da Unity e não são mais usados.</summary>
        private static void RemoverAssetsDoModelo()
        {
            foreach (string caminho in new[] { "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/PC_Renderer.asset", ModeloUrp })
            {
                if (AssetDatabase.LoadMainAssetAtPath(caminho) != null) AssetDatabase.DeleteAsset(caminho);
            }
        }
    }
}
