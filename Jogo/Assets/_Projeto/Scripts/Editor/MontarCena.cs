using System.Collections.Generic;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Inimigos;
using Jogo.Itens;
using Jogo.Jogador;
using Jogo.Mundo;
using Jogo.Sobrevivencia;
using Jogo.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Menu "Jogo > Montar cena do jogo": cria (ou reaproveita) materiais, prefabs e
    /// assets de dados, e monta a cena "Mar" completa: mar, jangada, jogador, entulho,
    /// tubarão, ilha e interface. Pode rodar de novo sempre que quiser recriar a cena.
    /// </summary>
    public static class MontarCena
    {
        private const string Raiz = "Assets/_Projeto";
        private const string CaminhoCena = Raiz + "/Cenas/Mar.unity";
        private const string CaminhoOndas = Raiz + "/Dados/ConfiguracaoOndas.asset";
        private const string CaminhoFundacao = Raiz + "/Prefabs/Fundacao.prefab";
        private const string CaminhoResources = Raiz + "/Resources";
        private const float TamanhoCelula = 1.5f;

        private static readonly Color CorCeu = new Color(0.62f, 0.84f, 0.97f);

        [MenuItem("Jogo/Montar cena do jogo", priority = 0)]
        public static void Montar()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Shader shaderLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader shaderSemLuz = Shader.Find("Universal Render Pipeline/Unlit");
            Shader shaderOceano = Shader.Find("Jogo/Oceano");
            if (shaderOceano == null)
            {
                EditorUtility.DisplayDialog("Falta o shader do oceano",
                    "Não achei o shader 'Jogo/Oceano'. Confira se Oceano.shader está em Assets/_Projeto/Shaders e se o Console mostra erro.", "OK");
                return;
            }

            // ---------- Pastas e assets ----------
            foreach (string pasta in new[] { "Cenas", "Prefabs", "Materiais", "Dados", "Resources" }) CriarPasta(Raiz, pasta);
            CriarPasta(CaminhoResources, "Itens");
            CriarPasta(CaminhoResources, "Receitas");

            Material madeira = ObterMaterial(Raiz + "/Materiais/Madeira.mat", shaderLit, new Color(0.74f, 0.52f, 0.31f));
            Material madeiraClara = ObterMaterial(Raiz + "/Materiais/MadeiraClara.mat", shaderLit, new Color(0.84f, 0.64f, 0.41f));
            Material madeiraEscura = ObterMaterial(Raiz + "/Materiais/MadeiraEscura.mat", shaderLit, new Color(0.47f, 0.31f, 0.19f));
            ObterMaterial(Raiz + "/Materiais/Oceano.mat", shaderOceano, null);
            ObterMaterial(Raiz + "/Materiais/Areia.mat", shaderLit, new Color(0.95f, 0.85f, 0.6f));
            ObterMaterial(Raiz + "/Materiais/Grama.mat", shaderLit, new Color(0.42f, 0.75f, 0.33f));
            ObterMaterial(Raiz + "/Materiais/GramaEscura.mat", shaderLit, new Color(0.3f, 0.6f, 0.3f));
            ObterMaterial(Raiz + "/Materiais/Tronco.mat", shaderLit, new Color(0.55f, 0.4f, 0.26f));
            ObterMaterial(Raiz + "/Materiais/Folhagem.mat", shaderLit, new Color(0.24f, 0.62f, 0.28f));
            ObterMaterial(Raiz + "/Materiais/Rocha.mat", shaderLit, new Color(0.55f, 0.57f, 0.6f));

            // Materiais base usados por código (ficam em Resources para irem no build do celular).
            ObterMaterial(CaminhoResources + "/MaterialBase.mat", shaderLit, Color.white);
            ObterMaterial(CaminhoResources + "/MaterialSemLuz.mat", shaderSemLuz, Color.white);

            ObterAsset<ConfiguracaoOndas>(CaminhoOndas);
            ObterAsset<Balanceamento>(CaminhoResources + "/Balanceamento.asset");
            foreach (ItemDefinicao item in BancoItens.CriarItensPadrao()) SalvarSeNaoExistir(item, CaminhoResources + "/Itens/" + item.id + ".asset");
            foreach (ReceitaDefinicao receita in BancoItens.CriarReceitasPadrao()) SalvarSeNaoExistir(receita, CaminhoResources + "/Receitas/" + receita.name + ".asset");
            CriarPrefabFundacao(madeira, madeiraClara, madeiraEscura);
            AssetDatabase.SaveAssets();

            // ---------- Cena ----------
            var cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Abrir uma cena nova descarta da memória os assets recém-criados; por isso
            // tudo é carregado de novo do disco a partir daqui.
            var configuracaoOndas = AssetDatabase.LoadAssetAtPath<ConfiguracaoOndas>(CaminhoOndas);
            var prefabFundacao = AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoFundacao);
            Material Carregar(string nome) => AssetDatabase.LoadAssetAtPath<Material>(Raiz + "/Materiais/" + nome + ".mat");

            ConfigurarAmbiente();

            var sol = new GameObject("Sol");
            var luz = sol.AddComponent<Light>();
            luz.type = LightType.Directional;
            luz.color = new Color(1f, 0.95f, 0.85f);
            luz.intensity = 1.2f;
            luz.shadows = LightShadows.Soft;
            sol.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            RenderSettings.sun = luz;

            var ondas = new GameObject("Ondas").AddComponent<Ondas>();
            Definir(ondas, "configuracao", configuracaoOndas);

            var oceano = new GameObject("Oceano");
            oceano.AddComponent<MeshFilter>();
            var desenhoOceano = oceano.AddComponent<MeshRenderer>();
            desenhoOceano.sharedMaterial = Carregar("Oceano");
            desenhoOceano.shadowCastingMode = ShadowCastingMode.Off;
            desenhoOceano.receiveShadows = false;
            oceano.AddComponent<OceanoMalha>();

            // Jangada
            var objetoJangada = new GameObject("Jangada");
            var jangada = objetoJangada.AddComponent<Jangada>();
            Definir(jangada, "prefabFundacao", prefabFundacao);
            var flutuacao = objetoJangada.AddComponent<FlutuacaoJangada>();

            // Jogador
            var objetoJogador = new GameObject("Jogador");
            objetoJogador.transform.position = new Vector3(0f, 1f, 0f);
            var corpo = objetoJogador.AddComponent<CharacterController>();
            corpo.height = 1.7f;
            corpo.radius = 0.3f;
            corpo.center = new Vector3(0f, 0.85f, 0f);
            corpo.stepOffset = 0.3f;
            corpo.slopeLimit = 45f;
            corpo.skinWidth = 0.03f;

            var cabeca = new GameObject("Cabeca") { tag = "MainCamera" };
            cabeca.transform.SetParent(objetoJogador.transform, false);
            cabeca.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var camera = cabeca.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = CorCeu;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 160f;
            camera.fieldOfView = 70f;
            cabeca.AddComponent<AudioListener>();

            var mao = new GameObject("Mao");
            mao.transform.SetParent(cabeca.transform, false);
            mao.transform.localPosition = new Vector3(0.35f, -0.3f, 0.6f);

            var controle = objetoJogador.AddComponent<JogadorControle>();
            Definir(controle, "cabeca", cabeca.transform);
            Definir(controle, "jangada", jangada);
            var ferramentas = objetoJogador.AddComponent<FerramentasJogador>();
            var gancho = objetoJogador.AddComponent<GanchoJogador>();
            Definir(gancho, "jogador", controle);
            Definir(gancho, "mao", mao.transform);
            Definir(gancho, "ferramentas", ferramentas);
            var pesca = objetoJogador.AddComponent<PescaJogador>();
            Definir(pesca, "jogador", controle);
            Definir(pesca, "ferramentas", ferramentas);
            Definir(pesca, "mao", mao.transform);
            Definir(ferramentas, "gancho", gancho);
            Definir(ferramentas, "pesca", pesca);
            Definir(ferramentas, "mao", mao.transform);
            var construtor = objetoJogador.AddComponent<ConstrutorJogador>();
            Definir(construtor, "jogador", controle);
            Definir(construtor, "jangada", jangada);
            var interacao = objetoJogador.AddComponent<InteracaoJogador>();
            Definir(interacao, "jogador", controle);
            Definir(interacao, "construtor", construtor);

            // Tubarão
            var tubarao = new GameObject("Tubarao").AddComponent<Tubarao>();
            Definir(tubarao, "jangada", jangada);
            Definir(tubarao, "jogador", controle);

            // Ilha
            var objetoIlha = new GameObject("Ilha");
            objetoIlha.transform.position = PosicaoInicialIlha();
            MontarIlha(objetoIlha.transform, Carregar("Areia"), Carregar("Grama"), Carregar("GramaEscura"),
                Carregar("Tronco"), Carregar("Folhagem"), Carregar("Rocha"));
            var ilha = objetoIlha.AddComponent<Ilha>();
            Definir(ilha, "jangada", objetoJangada.transform);
            Definir(ilha, "flutuacao", flutuacao);
            Definir(ilha, "jogador", controle);

            // Partida (estado, save, entrada, sobrevivência, entulho)
            var objetoPartida = new GameObject("Partida");
            var partida = objetoPartida.AddComponent<Partida>();
            Definir(partida, "jangada", jangada);
            Definir(partida, "flutuacao", flutuacao);
            Definir(partida, "jogador", controle);
            Definir(partida, "ilha", ilha);
            Definir(partida, "tubarao", tubarao);
            Definir(partida, "ondas", ondas);
            objetoPartida.AddComponent<EntradaJogador>();
            objetoPartida.AddComponent<StatusJogador>();
            var entulho = objetoPartida.AddComponent<GeradorEntulho>();
            Definir(entulho, "jangada", objetoJangada.transform);
            Definir(entulho, "flutuacao", flutuacao);

            // Interface
            var hud = new GameObject("HUD").AddComponent<HUD>();
            Definir(hud, "jogador", controle);
            Definir(hud, "interacao", interacao);
            Definir(hud, "gancho", gancho);
            Definir(hud, "pesca", pesca);
            Definir(hud, "ferramentas", ferramentas);
            Definir(hud, "construtor", construtor);
            Definir(hud, "tubarao", tubarao);
            Definir(hud, "flutuacao", flutuacao);

            // Dia e noite (gira o sol e muda as cores do céu)
            var ciclo = sol.AddComponent<CicloDia>();
            Definir(ciclo, "sol", luz);
            Definir(ciclo, "cameraPrincipal", camera);

            EditorSceneManager.SaveScene(cena, CaminhoCena);
            AdicionarNaBuild(CaminhoCena);
            Debug.Log("Cena 'Mar' montada em " + CaminhoCena + ". Aperte o Play! (Se quiser recomeçar do zero, use Menu > Novo jogo.)");
        }

        [MenuItem("Jogo/Apagar save (começar do zero)", priority = 10)]
        public static void ApagarSave()
        {
            string caminho = Partida.CaminhoSave;
            if (System.IO.File.Exists(caminho)) System.IO.File.Delete(caminho);
            if (System.IO.File.Exists(caminho + ".tmp")) System.IO.File.Delete(caminho + ".tmp");
            Debug.Log("Save apagado. O próximo Play começa um jogo novo.");
        }

        [MenuItem("Jogo/Teste: dar materiais e ferramentas (com o jogo rodando)", priority = 11)]
        public static void DarMateriaisDeTeste()
        {
            if (!Application.isPlaying || Partida.Instancia == null)
            {
                Debug.LogWarning("Aperte o Play primeiro.");
                return;
            }
            Partida p = Partida.Instancia;
            p.Dar("tabua", 40);
            p.Dar("plastico", 15);
            p.Dar("corda", 15);
            p.Dar("folha", 15);
            p.Dar("batata", 3);
            foreach (string id in new[] { "vara", "lanca", "purificador", "grelha", "rede", "horta", "vela", "cama", "copo" }) p.Dar(id, 1);
        }

        [MenuItem("Jogo/Preparar configurações do Android", priority = 20)]
        public static void PrepararAndroid()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // Identificador PROVISÓRIO: o definitivo vem junto com o nome do jogo (decisão do Arthur, seção 14 do plano).
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "br.jogo.jangada");
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC; // texturas comprimidas em ASTC
            Debug.Log("Android: tela deitada, IL2CPP, ARM64 e ASTC configurados. Para gerar o APK: Jogo > Gerar APK de teste.");
        }

        // ---------- Ilha ----------

        private static Vector3 PosicaoInicialIlha()
        {
            Vector3 frente = new Vector3(1f, 0f, 0.5f).normalized;
            Vector3 lado = new Vector3(-frente.z, 0f, frente.x);
            return frente * 300f + lado * 24f;
        }

        /// <summary>Altura do chão da praia/grama (para apoiar palmeiras e pedras).</summary>
        private static float AlturaChao(float x, float z)
        {
            float praia = Elipsoide(x, z, 0f, 0f, 19f, 17f, -0.95f, 1.3f);
            float grama = Elipsoide(x, z, 1f, 1f, 12f, 10f, -0.35f, 1.1f);
            return Mathf.Max(praia, grama);
        }

        private static float Elipsoide(float x, float z, float cx, float cz, float rx, float rz, float centroY, float raioY)
        {
            float a = 1f - Mathf.Pow((x - cx) / rx, 2f) - Mathf.Pow((z - cz) / rz, 2f);
            return a <= 0f ? -10f : centroY + raioY * Mathf.Sqrt(a);
        }

        private static void MontarIlha(Transform ilha, Material areia, Material grama, Material gramaEscura, Material tronco, Material folhagem, Material rocha)
        {
            ParteIlha("Praia", PrimitiveType.Sphere, ilha, new Vector3(0f, -0.95f, 0f), new Vector3(38f, 2.6f, 34f), Vector3.zero, areia, true);
            ParteIlha("Grama", PrimitiveType.Sphere, ilha, new Vector3(1f, -0.35f, 1f), new Vector3(24f, 2.2f, 20f), Vector3.zero, grama, true);
            ParteIlha("Morro", PrimitiveType.Sphere, ilha, new Vector3(3f, -0.5f, 2.5f), new Vector3(13f, 8f, 11f), Vector3.zero, gramaEscura, true);

            Vector2[] pedras = { new Vector2(11f, -6f), new Vector2(-12f, -5f), new Vector2(-4f, 11f), new Vector2(13f, 4f) };
            foreach (Vector2 p in pedras)
            {
                float y = AlturaChao(p.x, p.y);
                ParteIlha("Pedra", PrimitiveType.Sphere, ilha, new Vector3(p.x, y + 0.2f, p.y), new Vector3(1.6f, 1f, 1.3f), new Vector3(0f, p.x * 20f, 0f), rocha, false);
            }

            Vector2[] palmeiras = { new Vector2(-8f, -4f), new Vector2(6f, 7f), new Vector2(-5f, 8f), new Vector2(10f, -1f), new Vector2(-10f, 3f) };
            for (int i = 0; i < palmeiras.Length; i++)
            {
                Vector2 p = palmeiras[i];
                float baseY = AlturaChao(p.x, p.y);
                var palmeira = new GameObject("Palmeira").transform;
                palmeira.SetParent(ilha, false);
                palmeira.localPosition = new Vector3(p.x, baseY, p.y);
                palmeira.localRotation = Quaternion.Euler(0f, i * 67f, 0f);

                GameObject caule = ParteIlha("Tronco", PrimitiveType.Cylinder, palmeira, new Vector3(0f, 2.3f, 0f), new Vector3(0.38f, 2.4f, 0.38f), new Vector3(6f, 0f, 0f), tronco, false);
                caule.GetComponent<Collider>().enabled = true;
                for (int f = 0; f < 6; f++)
                {
                    var folha = new GameObject("Folha").transform;
                    folha.SetParent(palmeira, false);
                    folha.localPosition = new Vector3(0f, 4.7f, 0.5f);
                    folha.localRotation = Quaternion.Euler(0f, f * 60f, 0f);
                    ParteIlha("Folha", PrimitiveType.Cube, folha, new Vector3(0f, -0.25f, 1.2f), new Vector3(0.7f, 0.08f, 2.6f), new Vector3(18f, 0f, 0f), folhagem, false);
                }
            }
        }

        private static GameObject ParteIlha(string nome, PrimitiveType tipo, Transform pai, Vector3 posicao, Vector3 escala, Vector3 rotacao, Material material, bool colisorDeMalha)
        {
            GameObject parte = GameObject.CreatePrimitive(tipo);
            parte.name = nome;
            parte.transform.SetParent(pai, false);
            parte.transform.localPosition = posicao;
            parte.transform.localScale = escala;
            parte.transform.localRotation = Quaternion.Euler(rotacao);
            parte.GetComponent<MeshRenderer>().sharedMaterial = material;
            parte.isStatic = false;

            Collider colisor = parte.GetComponent<Collider>();
            if (colisorDeMalha)
            {
                // Esferas achatadas precisam de colisor de malha para o chão bater com o desenho.
                Object.DestroyImmediate(colisor);
                parte.AddComponent<MeshCollider>().sharedMesh = parte.GetComponent<MeshFilter>().sharedMesh;
            }
            else if (tipo == PrimitiveType.Cube)
            {
                Object.DestroyImmediate(colisor); // folhas não precisam de colisão
            }
            return parte;
        }

        // ---------- Ajudantes ----------

        private static void ConfigurarAmbiente()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.84f, 0.96f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.74f, 0.82f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.42f, 0.5f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = CorCeu;
            RenderSettings.fogStartDistance = 40f;
            RenderSettings.fogEndDistance = 115f;
        }

        private static void CriarPrefabFundacao(Material madeira, Material madeiraClara, Material madeiraEscura)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoFundacao) != null) return;

            float t = TamanhoCelula;
            var raiz = new GameObject("Fundacao");
            var colisor = raiz.AddComponent<BoxCollider>();
            colisor.size = new Vector3(t, 0.25f, t);
            colisor.center = new Vector3(0f, -0.125f, 0f);

            Material[] cores = { madeira, madeiraClara, madeira, madeiraEscura };
            float largura = t / cores.Length;
            for (int i = 0; i < cores.Length; i++)
            {
                CriarCubo("Tabua " + (i + 1), raiz.transform, new Vector3(-t * 0.5f + largura * (i + 0.5f), -0.06f, 0f), new Vector3(largura * 0.92f, 0.12f, t * 0.98f), cores[i]);
            }
            CriarCubo("Viga 1", raiz.transform, new Vector3(0f, -0.17f, t * 0.3f), new Vector3(t * 0.98f, 0.1f, 0.16f), madeiraEscura);
            CriarCubo("Viga 2", raiz.transform, new Vector3(0f, -0.17f, -t * 0.3f), new Vector3(t * 0.98f, 0.1f, 0.16f), madeiraEscura);

            PrefabUtility.SaveAsPrefabAsset(raiz, CaminhoFundacao);
            Object.DestroyImmediate(raiz);
        }

        private static void CriarCubo(string nome, Transform pai, Vector3 posicao, Vector3 escala, Material material)
        {
            GameObject cubo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubo.name = nome;
            Object.DestroyImmediate(cubo.GetComponent<BoxCollider>());
            cubo.transform.SetParent(pai, false);
            cubo.transform.localPosition = posicao;
            cubo.transform.localScale = escala;
            cubo.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static Material ObterMaterial(string caminho, Shader shader, Color? cor)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (material != null) return material;

            material = new Material(shader);
            if (cor.HasValue)
            {
                material.SetColor("_BaseColor", cor.Value);
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.1f);
            }
            AssetDatabase.CreateAsset(material, caminho);
            return material;
        }

        private static T ObterAsset<T>(string caminho) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(caminho);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, caminho);
            return asset;
        }

        private static void SalvarSeNaoExistir(ScriptableObject asset, string caminho)
        {
            if (AssetDatabase.LoadAssetAtPath<ScriptableObject>(caminho) != null) return;
            AssetDatabase.CreateAsset(asset, caminho);
        }

        private static void CriarPasta(string pai, string nome)
        {
            if (!AssetDatabase.IsValidFolder(pai + "/" + nome)) AssetDatabase.CreateFolder(pai, nome);
        }

        private static void Definir(Object alvo, string campo, Object valor)
        {
            var serializado = new SerializedObject(alvo);
            SerializedProperty propriedade = serializado.FindProperty(campo);
            if (propriedade == null)
            {
                Debug.LogError($"MontarCena: o campo '{campo}' não existe em {alvo.GetType().Name}.");
                return;
            }
            propriedade.objectReferenceValue = valor;
            serializado.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AdicionarNaBuild(string caminho)
        {
            var cenas = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            cenas.RemoveAll(c => c.path == caminho);
            cenas.Insert(0, new EditorBuildSettingsScene(caminho, true));
            EditorBuildSettings.scenes = cenas.ToArray();
        }
    }
}
