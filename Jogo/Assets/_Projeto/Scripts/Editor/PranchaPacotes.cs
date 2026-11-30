using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Jogo.Ferramentas
{
    /// <summary>Pranchas de inspeção, sem salvar cena, instanciar gameplay ou tocar no save.</summary>
    public static class PranchaPacotes
    {
        private const int Largura = 1920;
        private const int Altura = 1080;
        // A8-08: o Jogo/Toon azula tudo que fica abaixo do nível do mar (y = 0). As linhas de baixo da grade
        // tinham y negativo e saíam como silhuetas azuis; a vitrine inteira fica bem acima das ondas.
        private const float AlturaVitrine = 60f;
        private const int Colunas = 6;
        private const int Linhas = 3;
        private const int PorPagina = Colunas * Linhas;

        [MenuItem("Jogo/KayKit/Fotografar pranchas")]
        public static void Fotografar()
        {
            ImportarPacotesKayKit.GarantirImportados();
            string destino = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Capturas/pranchas"));
            Directory.CreateDirectory(destino);
            string[] caminhos = AssetDatabase.FindAssets("t:Model", new[] { ImportarPacotesKayKit.PastaModelos })
                .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, StringComparer.Ordinal).ToArray();
            var indice = new List<string> { "Pranchas KayKit: ordem alfabética; modelos normalizados por tamanho para inspeção.",
                "Animações: esqueleto de referência em repouso (os FBX de animação contêm apenas o rig)." };
            foreach (var grupo in caminhos.GroupBy(p => p.Substring(ImportarPacotesKayKit.PastaModelos.Length + 1).Split('/')[0]))
            {
                string[] modelos = grupo.ToArray();
                int paginas = (modelos.Length + PorPagina - 1) / PorPagina;
                for (int pagina = 0; pagina < paginas; pagina++)
                {
                    string nome = grupo.Key + (pagina == 0 ? "" : "_" + (pagina + 1).ToString("00")) + ".png";
                    FotografarPagina(modelos.Skip(pagina * PorPagina).Take(PorPagina).ToArray(), Path.Combine(destino, nome), indice);
                    Debug.Log("[PranchaPacotes] " + nome + " (" + (pagina + 1) + "/" + paginas + ")");
                }
            }
            File.WriteAllLines(Path.Combine(destino, "indice.txt"), indice, new UTF8Encoding(false));
            Debug.Log("[PranchaPacotes] Concluído: " + caminhos.Length + " FBX em " + destino);
        }

        private static void FotografarPagina(string[] modelos, string destino, List<string> indice)
        {
            Scene anterior = SceneManager.GetActiveScene();
            // Em batchmode a cena ativa costuma ser "sem nome": o Unity recusa abrir outra por cima
            // ("Cannot create a new scene additively with an untitled scene unsaved"); aí a página usa Single.
            bool unica = string.IsNullOrEmpty(anterior.path);
            Scene temporaria = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, unica ? NewSceneMode.Single : NewSceneMode.Additive);
            RenderTexture alvo = null;
            Texture2D leitura = null;
            RenderTexture alvoAnterior = RenderTexture.active;
            try
            {
                SceneManager.SetActiveScene(temporaria);
                RenderSettings.fog = false;
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.64f, .64f, .64f);
                RenderSettings.ambientIntensity = 1f;
                RenderSettings.reflectionIntensity = 0f;
                var luz = new GameObject("Luz neutra da prancha").AddComponent<Light>();
                luz.type = LightType.Directional;
                luz.color = Color.white;
                luz.intensity = 1f;
                luz.shadows = LightShadows.None;
                luz.transform.rotation = Quaternion.Euler(50f, -35f, 0);
                RenderSettings.sun = luz;
                Camera camera = new GameObject("Câmera da prancha").AddComponent<Camera>();
                camera.enabled = false;
                camera.cameraType = CameraType.Game;
                camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(temporaria);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.17f, .18f, .19f);
                camera.orthographic = true;
                camera.orthographicSize = 5.4f;
                camera.aspect = (float)Largura / Altura;
                camera.nearClipPlane = .1f;
                camera.farClipPlane = 100f;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.transform.SetPositionAndRotation(new Vector3(0, AlturaVitrine, -30), Quaternion.identity);
                Material itens = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesKayKit.CaminhoMatItens);
                Font fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                for (int i = 0; i < modelos.Length; i++)
                {
                    bool animacao = modelos[i].Contains("/Animacoes/");
                    GameObject fbx = animacao ? ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.Skeletons, "Skeleton_Minion")
                        : AssetDatabase.LoadAssetAtPath<GameObject>(modelos[i]);
                    if (fbx == null) throw new InvalidOperationException("FBX ausente na prancha: " + modelos[i]);
                    var suporte = new GameObject("Modelo " + i);
                    var instancia = UnityEngine.Object.Instantiate(fbx, suporte.transform);
                    instancia.name = Path.GetFileNameWithoutExtension(modelos[i]);
                    foreach (Animator animator in instancia.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                    ImportarPacotesKayKit.AplicarMaterial(instancia, itens);
                    // Rodar o objeto equivale a observar de cima e de lado, com grade no plano da imagem.
                    instancia.transform.rotation = Quaternion.Euler(24f, -35f, 0f);
                    Renderer[] renderers = instancia.GetComponentsInChildren<Renderer>(true);
                    bool temLimites = false;
                    Bounds limites = default;
                    foreach (Renderer renderer in renderers)
                    {
                        if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                        if (!temLimites) { limites = renderer.bounds; temLimites = true; }
                        else limites.Encapsulate(renderer.bounds);
                    }
                    if (!temLimites) throw new InvalidOperationException("FBX sem malha visível na prancha: " + modelos[i]);
                    float escala = 2.35f / Mathf.Max(.001f, Mathf.Max(limites.size.x, limites.size.y));
                    instancia.transform.localScale *= escala;
                    instancia.transform.position -= limites.center * escala;
                    float x = (i % Colunas - (Colunas - 1) * .5f) * 3.15f;
                    float y = AlturaVitrine + ((Linhas - 1) * .5f - i / Colunas) * 3.35f + .3f;
                    suporte.transform.position = new Vector3(x, y, 0);
                    var rotulo = new GameObject("Nome do modelo").AddComponent<TextMesh>();
                    rotulo.text = QuebrarNome(instancia.name);
                    rotulo.font = fonte;
                    rotulo.fontSize = 32;
                    rotulo.characterSize = .075f;
                    rotulo.anchor = TextAnchor.UpperCenter;
                    rotulo.alignment = TextAlignment.Center;
                    rotulo.color = Color.white;
                    rotulo.GetComponent<MeshRenderer>().sharedMaterial = fonte.material;
                    rotulo.transform.position = new Vector3(x, y - 1.25f, -5f);
                    indice.Add(Path.GetFileName(destino) + " | " + (i + 1) + " | " + modelos[i]);
                }
                alvo = new RenderTexture(Largura, Altura, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                alvo.Create();
                leitura = new Texture2D(Largura, Altura, TextureFormat.RGB24, false);
                camera.targetTexture = alvo;
                var pedido = new RenderPipeline.StandardRequest { destination = alvo };
                for (int quadro = 0; quadro < 2; quadro++)
                {
                    if (RenderPipeline.SupportsRenderRequest(camera, pedido)) RenderPipeline.SubmitRenderRequest(camera, pedido);
                    else camera.Render();
                }
                RenderTexture.active = alvo;
                leitura.ReadPixels(new Rect(0, 0, Largura, Altura), 0, 0);
                leitura.Apply(false);
                File.WriteAllBytes(destino, leitura.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = alvoAnterior;
                if (alvo != null) { alvo.Release(); UnityEngine.Object.DestroyImmediate(alvo); }
                if (leitura != null) UnityEngine.Object.DestroyImmediate(leitura);
                if (!unica) EditorSceneManager.CloseScene(temporaria, true);
                if (!unica && anterior.IsValid() && anterior.isLoaded) SceneManager.SetActiveScene(anterior);
            }
        }

        private static string QuebrarNome(string nome)
        {
            if (nome.Length <= 25) return nome;
            int corte = nome.LastIndexOf('_', Math.Min(24, nome.Length - 1));
            if (corte <= 0) corte = 24;
            return nome.Substring(0, corte) + "\n" + nome.Substring(corte);
        }
    }
}
