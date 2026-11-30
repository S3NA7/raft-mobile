using System.IO;
using System.Reflection;
using Jogo.Jogador;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Fotos dos braços sozinhos, sem água nem jogo na frente: segurando um cabo (visão do jogo e duas de perto) e 8
    /// fases da braçada. Serve para comparar antes e depois de mexer na pose. Uma prancha em Capturas/bracos.
    /// Uso: rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.FotografarBracos.Gerar -ComGraficos
    /// A variável de ambiente JOGO_BRACOS_NOME muda o nome do arquivo (por exemplo, "antes").
    /// </summary>
    public static class FotografarBracos
    {
        private const int Largura = 640, Altura = 360, Colunas = 4;

        [MenuItem("Jogo/Fotografar braços", priority = 49)]
        public static void Gerar()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.66f, 0.72f);
            var sol = new GameObject("Sol").AddComponent<Light>();
            sol.type = LightType.Directional;
            sol.intensity = 1.1f;
            sol.transform.rotation = Quaternion.Euler(48f, 28f, 0f);

            var cabeca = new GameObject("Cabeca").transform;
            Transform mao = new GameObject("Mao").transform;
            mao.SetParent(cabeca, false);
            mao.localPosition = ProjecaoMao.PosicaoReferencia;
            mao.localRotation = ProjecaoMao.GiroRepouso;
            GameObject modelo = Object.Instantiate(Resources.Load<GameObject>("Modelos/Personagens/Bracos"), mao);
            if (!modelo.TryGetComponent(out BracosPrimeiraPessoa bracos)) bracos = modelo.AddComponent<BracosPrimeiraPessoa>();
            if (!bracos.Preparar(mao)) throw new System.InvalidOperationException("[FotografarBracos] braços incompletos");

            // O cabo de prova fica como os itens: em pé na pega, com o giro das ferramentas.
            GameObject cabo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cabo.transform.SetParent(mao, false);
            cabo.transform.localRotation = (Quaternion)typeof(BracosPrimeiraPessoa)
                .GetField("GiroFerramenta", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            cabo.transform.localScale = new Vector3(0.028f, 0.17f, 0.028f); // 2,8 cm de grossura, 34 cm de altura

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.36f, 0.62f, 0.76f);
            camera.nearClipPlane = 0.02f;
            camera.aspect = (float)Largura / Altura;

            var prancha = new Texture2D(Largura * Colunas, Altura * 3, TextureFormat.RGB24, false);
            for (int i = 0; i < 10; i++) bracos.Atualizar(1f, 0f, 0f, 0f, 0f, 0f, 1f);
            Foto(camera, modelo, prancha, 0, 0, Vector3.zero, Vector3.forward, ProjecaoMao.CampoVisual);
            Foto(camera, modelo, prancha, 1, 0, mao.position + new Vector3(-0.22f, 0.1f, -0.1f), mao.position, 45f, true);
            Foto(camera, modelo, prancha, 2, 0, mao.position + new Vector3(0.02f, 0.28f, -0.06f), mao.position, 45f, true);
            Foto(camera, modelo, prancha, 3, 0, mao.position + new Vector3(-0.16f, -0.02f, 0.24f), mao.position, 45f, true);

            cabo.SetActive(false);
            for (int fase = 0; fase < 8; fase++)
            {
                bracos.Atualizar(1f, 1f, fase / 8f, 1f, 0f, 0f, 0f);
                Foto(camera, modelo, prancha, fase % Colunas, 1 + fase / Colunas, Vector3.zero, Vector3.forward, ProjecaoMao.CampoVisual);
            }
            prancha.Apply();

            string nome = System.Environment.GetEnvironmentVariable("JOGO_BRACOS_NOME");
            if (string.IsNullOrEmpty(nome)) nome = "bracos";
            string pasta = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Capturas", "bracos"));
            Directory.CreateDirectory(pasta);
            string arquivo = Path.Combine(pasta, nome + ".png");
            File.WriteAllBytes(arquivo, prancha.EncodeToPNG());
            Object.DestroyImmediate(prancha);
            Debug.Log("[FotografarBracos] " + arquivo);
        }

        /// <summary>Desenha a malha já deformada pelos ossos (fora do Play, o Unity não atualiza a malha com ossos).</summary>
        private static void Foto(Camera camera, GameObject modelo, Texture2D prancha, int coluna, int linha,
            Vector3 posicao, Vector3 alvo, float campo, bool olharParaOAlvo = false)
        {
            var copias = new System.Collections.Generic.List<GameObject>();
            var escondidos = new System.Collections.Generic.List<SkinnedMeshRenderer>();
            foreach (SkinnedMeshRenderer pele in modelo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!pele.enabled) continue;
                var malha = new Mesh();
                pele.BakeMesh(malha, true);
                var copia = new GameObject("Copia", typeof(MeshFilter), typeof(MeshRenderer));
                copia.transform.SetPositionAndRotation(pele.transform.position, pele.transform.rotation);
                copia.transform.localScale = pele.transform.lossyScale;
                copia.GetComponent<MeshFilter>().sharedMesh = malha;
                copia.GetComponent<MeshRenderer>().sharedMaterials = pele.sharedMaterials;
                copias.Add(copia);
                pele.enabled = false;
                escondidos.Add(pele);
            }

            camera.fieldOfView = campo;
            camera.transform.SetPositionAndRotation(posicao, olharParaOAlvo
                ? Quaternion.LookRotation(alvo - posicao, Vector3.up) : Quaternion.LookRotation(alvo, Vector3.up));
            var textura = new RenderTexture(Largura, Altura, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            RenderTexture anterior = RenderTexture.active;
            try
            {
                camera.targetTexture = textura;
                camera.Render();
                RenderTexture.active = textura;
                prancha.ReadPixels(new Rect(0f, 0f, Largura, Altura), coluna * Largura, (2 - linha) * Altura, false);
            }
            finally
            {
                RenderTexture.active = anterior;
                camera.targetTexture = null;
                textura.Release();
                Object.DestroyImmediate(textura);
                foreach (GameObject copia in copias)
                {
                    Object.DestroyImmediate(copia.GetComponent<MeshFilter>().sharedMesh);
                    Object.DestroyImmediate(copia);
                }
                foreach (SkinnedMeshRenderer pele in escondidos) pele.enabled = true;
            }
        }
    }
}
