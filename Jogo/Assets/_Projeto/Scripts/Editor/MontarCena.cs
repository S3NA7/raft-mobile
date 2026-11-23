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
using UnityEngine.Rendering.Universal;
using Jogo.Qualidade;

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

            // P3-01: todos os objetos usam o shader próprio Jogo/Toon (luz suave, sombra colorida, cáusticas).
            Shader shaderLit = Shader.Find("Jogo/Toon") ?? Shader.Find("Universal Render Pipeline/Lit");
            Shader shaderToon = shaderLit;
            Shader shaderSemLuz = Shader.Find("Universal Render Pipeline/Unlit");
            Shader shaderOceano = Shader.Find("Jogo/Oceano");
            if (shaderOceano == null)
            {
                EditorUtility.DisplayDialog("Falta o shader do oceano",
                    "Não achei o shader 'Jogo/Oceano'. Confira se Oceano.shader está em Assets/_Projeto/Shaders e se o Console mostra erro.", "OK");
                return;
            }

            // ---------- Pastas e assets ----------
            foreach (string pasta in new[] { "Cenas", "Prefabs", "Materiais", "Dados", "Resources", "Texturas" }) CriarPasta(Raiz, pasta);
            CriarPasta(CaminhoResources, "Itens");
            CriarPasta(CaminhoResources, "Receitas");

            Material madeira = ObterMaterial(Raiz + "/Materiais/Madeira.mat", shaderLit, new Color(0.74f, 0.52f, 0.31f));
            Material madeiraClara = ObterMaterial(Raiz + "/Materiais/MadeiraClara.mat", shaderLit, new Color(0.84f, 0.64f, 0.41f));
            Material madeiraEscura = ObterMaterial(Raiz + "/Materiais/MadeiraEscura.mat", shaderLit, new Color(0.47f, 0.31f, 0.19f));
            LigarTexturasAgua(ObterMaterial(Raiz + "/Materiais/Oceano.mat", shaderOceano, null));
            Material ceu = ObterMaterialCeu();
            ObterMaterial(Raiz + "/Materiais/Areia.mat", shaderLit, new Color(0.95f, 0.85f, 0.6f));
            ObterMaterial(Raiz + "/Materiais/Grama.mat", shaderLit, new Color(0.42f, 0.75f, 0.33f));
            ObterMaterial(Raiz + "/Materiais/GramaEscura.mat", shaderLit, new Color(0.3f, 0.6f, 0.3f));
            ObterMaterial(Raiz + "/Materiais/Tronco.mat", shaderLit, new Color(0.55f, 0.4f, 0.26f));
            ObterMaterial(Raiz + "/Materiais/Folhagem.mat", shaderLit, new Color(0.24f, 0.62f, 0.28f));
            ObterMaterial(Raiz + "/Materiais/Rocha.mat", shaderLit, new Color(0.55f, 0.57f, 0.6f));

            // Materiais base usados por código (ficam em Resources para irem no build do celular).
            ObterMaterial(CaminhoResources + "/MaterialBase.mat", shaderLit, Color.white);
            ObterMaterial(CaminhoResources + "/MaterialSemLuz.mat", shaderSemLuz, Color.white);
            ObterMaterial(CaminhoResources + "/MaterialFantasma.mat", Shader.Find("Jogo/Fantasma"), null); // P3-06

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
            if (ceu != null) ceu = Carregar("Ceu");

            ConfigurarAmbiente(ceu);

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
            objetoJangada.AddComponent<PlataformaJangada>(); // E9: o jogador anda nela pela IPlataforma
            objetoJangada.AddComponent<MascaraAguaJangada>(); // o mar não cobre o convés + espuma (P2-05)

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
            camera.clearFlags = ceu != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            camera.backgroundColor = CorCeu;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 240f; // o mar vai até 200 m (P2-04); a neblina fecha antes
            camera.fieldOfView = 70f;
            cabeca.AddComponent<AudioListener>();
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            // Pós-processamento leve (P1-05): Volume global com o perfil do jogo.
            var objetoPos = new GameObject("Pos-processamento");
            var volume = objetoPos.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = ObterPerfilPos();
            objetoPos.AddComponent<PosProcessamento>();

            var mao = new GameObject("Mao");
            mao.transform.SetParent(cabeca.transform, false);
            // Canto inferior direito, mais baixa e inclinada para exibir os dedos sem tapar o botão principal.
            mao.transform.localPosition = new Vector3(0.34f, -0.25f, 0.54f);
            mao.transform.localRotation = Quaternion.Euler(26f, -14f, 10f);
            // P4-03: braço e mão modelados no Blender (a ferramenta encaixa na palma, na origem da "Mao").
            mao.AddComponent<AnimacaoMao>(); // P4-03: balanço, arremesso, puxão, golpe, comer e beber (Antigravity)
            var braco = Resources.Load<GameObject>("Modelos/Personagens/Mao");
            if (braco != null)
            {
                var objetoBraco = (GameObject)PrefabUtility.InstantiatePrefab(braco, mao.transform);
                objetoBraco.name = "Braco";
                // Mesma escala (0,55) e eixo Y do cabo que FabricaVisual.CriarFerramenta; giro em Y vira os dedos para a câmera.
                objetoBraco.transform.localPosition = Vector3.zero;
                objetoBraco.transform.localRotation = Quaternion.Euler(-15f, 30f, -10f) * Quaternion.Euler(0f, -42f, 0f);
                objetoBraco.transform.localScale = Vector3.one * 0.55f;
            }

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
            MontarIlha(objetoIlha.transform, ObterMaterial(Raiz + "/Materiais/TerrenoIlha.mat", shaderToon, Color.white));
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

            // Água (P2): entulhos e ilha para a espuma; embaixo d'água com partículas presas à câmera.
            var objetoAgua = new GameObject("Agua");
            objetoAgua.AddComponent<AguaGlobais>();
            var embaixo = objetoAgua.AddComponent<EmbaixoDagua>();
            Definir(embaixo, "particulas", CriarParticulasSubmersas(camera.transform));
            Definir(embaixo, "raios", CriarRaiosDeSol(objetoAgua.transform));
            CriarRespingos(objetoAgua.transform);

            // Tempestade (P1-06): chuva fina presa ao corpo do jogador (só gira para os lados).
            var clima = new GameObject("Clima");
            var tempestade = clima.AddComponent<Tempestade>();
            Definir(tempestade, "chuva", CriarChuva(objetoJogador.transform));

            // Dia e noite (gira o sol e muda as cores do céu)
            var ciclo = sol.AddComponent<CicloDia>();
            Definir(ciclo, "sol", luz);
            Definir(ciclo, "cameraPrincipal", camera);
            Definir(ciclo, "materialCeu", ceu);
            Definir(ciclo, "texturaCausticas", AssetDatabase.LoadAssetAtPath<Texture2D>(Raiz + "/Texturas/Causticas.png"));

            AssetDatabase.SaveAssets(); // grava também o Chuva.mat e o perfil de pós ajustados acima
            EditorSceneManager.SaveScene(cena, CaminhoCena);
            AdicionarNaBuild(CaminhoCena);
            Debug.Log("Cena 'Mar' montada em " + CaminhoCena + ". Aperte o Play! (Se quiser recomeçar do zero, use Menu > Novo jogo.)");
        }

        [MenuItem("Jogo/Apagar save (começar do zero)", priority = 10)]
        public static void ApagarSave()
        {
            string erro = new ArmazemSave(Partida.PastaSave).Apagar(Partida.EspacoAtual);
            Debug.Log(erro == null
                ? $"Save do espaço {Partida.EspacoAtual} apagado. O próximo Play começa um jogo novo."
                : "Não consegui apagar o save: " + erro);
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

        /// <summary>Altura do chão da ilha (terreno esculpido do P5-01, mesma conta da malha).</summary>
        private static float AlturaChao(float x, float z) => GerarTerrenoIlha.Altura(x, z);

        /// <summary>
        /// Ilha (P5-01, P5-02 e P5-04): terreno esculpido com cor de vértice (GerarTerrenoIlha, do
        /// Antigravity), palmeiras, pedras, arbustos, capim e flores dos pacotes CC0 da Kenney
        /// (Resources/Modelos/Ilha), tudo com o shader Jogo/Toon. Posições fixas (sempre igual).
        /// </summary>
        private static void MontarIlha(Transform ilha, Material terreno)
        {
            Mesh malha = AssetDatabase.LoadAssetAtPath<Mesh>(Raiz + "/Modelos/Ilha/TerrenoIlha.asset");
            if (malha == null) malha = GerarTerrenoIlha.Gerar();
            var chao = new GameObject("Terreno");
            chao.transform.SetParent(ilha, false);
            chao.AddComponent<MeshFilter>().sharedMesh = malha;
            var desenhoChao = chao.AddComponent<MeshRenderer>();
            desenhoChao.sharedMaterial = terreno;
            desenhoChao.shadowCastingMode = ShadowCastingMode.Off; // o chão quase plano só recebe sombra
            chao.AddComponent<MeshCollider>().sharedMesh = malha;

            // Palmeiras: em pares e trios, inclinadas para o mar, com tipos variados.
            (string tipo, Vector2 p, float giro)[] palmeiras =
            {
                ("palmeira_curva_detalhe", new Vector2(-7.5f, -3.5f), 200f),
                ("palmeira_reta_detalhe", new Vector2(-6.2f, -1.8f), 40f),
                ("palmeira_curva", new Vector2(5.5f, 6.5f), 20f),
                ("palmeira_reta", new Vector2(3.8f, 7.6f), 130f),
                ("palmeira_curva_detalhe", new Vector2(-4.5f, 7.2f), 300f),
                ("palmeira_curva", new Vector2(8.8f, -1.5f), 95f),
                ("palmeira_reta_detalhe", new Vector2(-9.2f, 2.8f), 250f),
            };
            foreach (var (tipo, p, giro) in palmeiras)
            {
                GameObject palmeira = ColocarNaIlha(ilha, "Ilha/" + tipo, p, giro, 1f);
                if (palmeira == null) continue;
                var tronco = palmeira.AddComponent<CapsuleCollider>(); // o jogador não atravessa o tronco
                tronco.radius = 0.25f;
                tronco.height = 4f;
                tronco.center = new Vector3(0f, 2f, 0f);
            }

            // Pedras: com areia na beira, grandes no platô.
            (string tipo, Vector2 p, float giro, float escala)[] pedras =
            {
                ("pedra_areia_a", new Vector2(10.5f, -5.5f), 30f, 1f),
                ("pedra_areia_b", new Vector2(-11f, -4.5f), 110f, 1.1f),
                ("pedra_areia_c", new Vector2(-3.5f, 10.5f), 200f, 0.9f),
                ("pedra_areia_a", new Vector2(11.5f, 3.5f), 280f, 0.8f),
                ("pedra_grande_b", new Vector2(4.2f, 2.8f), 60f, 0.9f),
                ("pedra_grande_c", new Vector2(-2.5f, -6f), 160f, 0.7f),
            };
            foreach (var (tipo, p, giro, escala) in pedras)
            {
                GameObject pedra = ColocarNaIlha(ilha, "Ilha/" + tipo, p, giro, escala);
                if (pedra == null) continue;
                Bounds b = LimitesLocais(pedra);
                var caixa = pedra.AddComponent<BoxCollider>();
                caixa.center = b.center;
                caixa.size = b.size * 0.85f;
            }

            // Arbustos, capim e flores espalhados no platô de grama (sorteio fixo).
            var sorteio = new System.Random(4242);
            string[] miudos = { "arbusto", "arbusto_grande", "capim", "capim", "capim", "flor_amarela", "flor_vermelha", "capim" };
            int colocados = 0;
            for (int tentativa = 0; tentativa < 400 && colocados < 34; tentativa++)
            {
                float x = (float)(sorteio.NextDouble() * 24.0 - 12.0);
                float z = (float)(sorteio.NextDouble() * 22.0 - 11.0);
                if (AlturaChao(x, z) < 0.7f) continue; // só na grama, longe da areia
                string tipo = miudos[sorteio.Next(miudos.Length)];
                float escala = 0.8f + (float)sorteio.NextDouble() * 0.5f;
                if (ColocarNaIlha(ilha, "Ilha/" + tipo, new Vector2(x, z), (float)sorteio.NextDouble() * 360f, escala) != null) colocados++;
            }
        }

        /// <summary>Instancia um prefab de Resources/Modelos na ilha, apoiado no chão.</summary>
        private static GameObject ColocarNaIlha(Transform ilha, string caminho, Vector2 p, float giro, float escala)
        {
            var prefab = Resources.Load<GameObject>("Modelos/" + caminho);
            if (prefab == null)
            {
                Debug.LogWarning("[MontarCena] Falta o prefab Modelos/" + caminho + " (rode Jogo > Importar modelos dos pacotes).");
                return null;
            }
            var objeto = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ilha);
            objeto.transform.localPosition = new Vector3(p.x, AlturaChao(p.x, p.y) - 0.05f, p.y);
            objeto.transform.localRotation = Quaternion.Euler(0f, giro, 0f);
            objeto.transform.localScale = Vector3.one * escala;
            return objeto;
        }

        private static Bounds LimitesLocais(GameObject objeto)
        {
            var limites = new Bounds(Vector3.zero, Vector3.zero);
            bool primeiro = true;
            foreach (MeshFilter filtro in objeto.GetComponentsInChildren<MeshFilter>())
            {
                if (filtro.sharedMesh == null) continue;
                Bounds b = filtro.sharedMesh.bounds;
                Matrix4x4 m = objeto.transform.worldToLocalMatrix * filtro.transform.localToWorldMatrix;
                Vector3 c = m.MultiplyPoint3x4(b.center);
                // Meia-largura certa com rotação: soma dos módulos das colunas da matriz.
                Vector3 e = new Vector3(
                    Mathf.Abs(m.m00) * b.extents.x + Mathf.Abs(m.m01) * b.extents.y + Mathf.Abs(m.m02) * b.extents.z,
                    Mathf.Abs(m.m10) * b.extents.x + Mathf.Abs(m.m11) * b.extents.y + Mathf.Abs(m.m12) * b.extents.z,
                    Mathf.Abs(m.m20) * b.extents.x + Mathf.Abs(m.m21) * b.extents.y + Mathf.Abs(m.m22) * b.extents.z);
                var local = new Bounds(c, e * 2f);
                if (primeiro) { limites = local; primeiro = false; }
                else limites.Encapsulate(local);
            }
            return limites;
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

        /// <summary>
        /// Chuva da tempestade (P1-06): gotas finas e muitas (riscos curtos e claros, não grossos).
        /// Começa parada: quem liga e regula é o componente Tempestade.
        /// </summary>
        private static ParticleSystem CriarChuva(Transform suporte)
        {
            var objeto = new GameObject("Chuva");
            objeto.transform.SetParent(suporte, false);
            objeto.transform.localPosition = new Vector3(0f, 10f, 3f);

            var particulas = objeto.AddComponent<ParticleSystem>();
            particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule principal = particulas.main;
            principal.loop = true;
            principal.playOnAwake = false;
            principal.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 0.95f);
            principal.startSpeed = 0f;
            principal.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.032f);
            principal.startColor = new ParticleSystem.MinMaxGradient(new Color(0.86f, 0.92f, 1f, 0.45f), new Color(0.92f, 0.96f, 1f, 0.7f));
            principal.maxParticles = 2600;
            principal.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emissao = particulas.emission;
            emissao.rateOverTime = 0f;

            ParticleSystem.ShapeModule forma = particulas.shape;
            forma.shapeType = ParticleSystemShapeType.Box;
            forma.scale = new Vector3(18f, 0.1f, 18f); // perto de quem joga, onde a chuva aparece

            ParticleSystem.VelocityOverLifetimeModule velocidade = particulas.velocityOverLifetime;
            velocidade.enabled = true;
            velocidade.space = ParticleSystemSimulationSpace.World;
            velocidade.x = new ParticleSystem.MinMaxCurve(-2.2f, -1.6f);
            velocidade.y = new ParticleSystem.MinMaxCurve(-24f, -20f);
            velocidade.z = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);

            var desenho = objeto.GetComponent<ParticleSystemRenderer>();
            desenho.renderMode = ParticleSystemRenderMode.Stretch;
            desenho.lengthScale = 1f;
            desenho.velocityScale = 0.03f; // riscos de ~0,7 m: chuva fina, não cordas
            desenho.shadowCastingMode = ShadowCastingMode.Off;
            desenho.receiveShadows = false;
            desenho.sharedMaterial = MaterialChuva();
            return particulas;
        }

        /// <summary>Respingos (P2-06): gotas brancas que sobem e caem, emitidas sob demanda pelo Respingos.cs.</summary>
        private static void CriarRespingos(Transform pai)
        {
            var objeto = new GameObject("Respingos");
            objeto.transform.SetParent(pai, false);
            var particulas = objeto.AddComponent<ParticleSystem>();
            particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule principal = particulas.main;
            principal.loop = false;
            principal.playOnAwake = false;
            principal.duration = 1f;
            principal.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.85f);
            principal.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.2f); // multiplicado pela força
            principal.startColor = new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.98f, 1f, 0.9f), new Color(1f, 1f, 1f, 1f));
            principal.gravityModifier = 1.2f;
            principal.maxParticles = 300;
            principal.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emissao = particulas.emission;
            emissao.enabled = false; // só Emit() sob demanda

            ParticleSystem.ShapeModule forma = particulas.shape;
            forma.shapeType = ParticleSystemShapeType.Cone;
            forma.angle = 28f;
            forma.radius = 0.25f;
            forma.rotation = new Vector3(-90f, 0f, 0f); // para cima

            ParticleSystem.SizeOverLifetimeModule tamanho = particulas.sizeOverLifetime;
            tamanho.enabled = true;
            tamanho.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

            var desenho = objeto.GetComponent<ParticleSystemRenderer>();
            desenho.renderMode = ParticleSystemRenderMode.Billboard;
            desenho.shadowCastingMode = ShadowCastingMode.Off;
            desenho.receiveShadows = false;
            desenho.sharedMaterial = MaterialChuva(); // bolinha macia transparente
            objeto.AddComponent<Respingos>();
        }

        /// <summary>
        /// Raios de sol embaixo d'água (P2-07): faixas de luz descendo da superfície em volta do jogador
        /// (shader Jogo/RaiosSol, aditivo; só aparecem com _Submerso = 1). Presos ao corpo (só giram de lado).
        /// </summary>
        private static GameObject CriarRaiosDeSol(Transform corpo)
        {
            const string caminhoMaterial = Raiz + "/Materiais/RaiosSol.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(caminhoMaterial);
            if (material == null)
            {
                material = new Material(Shader.Find("Jogo/RaiosSol"));
                AssetDatabase.CreateAsset(material, caminhoMaterial);
            }
            material.SetFloat("_Intensidade", 0.2f);
            EditorUtility.SetDirty(material);

            var raiz = new GameObject("Raios de sol");
            raiz.transform.SetParent(corpo, false);
            Mesh quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var aleatorio = new System.Random(7);
            for (int i = 0; i < 9; i++)
            {
                var raio = new GameObject("Raio " + (i + 1));
                raio.transform.SetParent(raiz.transform, false);
                float angulo = (float)aleatorio.NextDouble() * 360f;
                float distancia = 3f + (float)aleatorio.NextDouble() * 9f;
                float largura = 1.2f + (float)aleatorio.NextDouble() * 1.8f;
                float comprimento = 9f + (float)aleatorio.NextDouble() * 7f;
                Vector3 lado = Quaternion.Euler(0f, angulo, 0f) * Vector3.forward * distancia;
                // O quad vai da superfície (y = 0 local da água ~ altura do corpo) para baixo, inclinado como a luz.
                raio.transform.localPosition = new Vector3(lado.x, -comprimento * 0.5f, lado.z);
                // De frente para o centro (não de perfil) e de cabeça para baixo: o uv v = 0 fica na superfície.
                raio.transform.localRotation = Quaternion.Euler(0f, angulo, 192f);
                raio.transform.localScale = new Vector3(largura, comprimento, 1f);
                raio.AddComponent<MeshFilter>().sharedMesh = quad;
                var desenho = raio.AddComponent<MeshRenderer>();
                desenho.sharedMaterial = material;
                desenho.shadowCastingMode = ShadowCastingMode.Off;
                desenho.receiveShadows = false;
            }
            raiz.SetActive(false);
            return raiz;
        }

        /// <summary>Partículas em suspensão embaixo d'água (P2-07): pontinhos claros flutuando devagar.</summary>
        private static ParticleSystem CriarParticulasSubmersas(Transform camera)
        {
            var objeto = new GameObject("Particulas embaixo d'agua");
            objeto.transform.SetParent(camera, false);

            var particulas = objeto.AddComponent<ParticleSystem>();
            particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule principal = particulas.main;
            principal.loop = true;
            principal.playOnAwake = false;
            principal.prewarm = true;
            principal.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            principal.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            principal.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
            principal.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 1f, 0.96f, 0.35f), new Color(0.92f, 1f, 1f, 0.7f));
            principal.maxParticles = 300;
            principal.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emissao = particulas.emission;
            emissao.rateOverTime = 55f;

            ParticleSystem.ShapeModule forma = particulas.shape;
            forma.shapeType = ParticleSystemShapeType.Box;
            forma.scale = new Vector3(10f, 6f, 10f);

            ParticleSystem.NoiseModule ruido = particulas.noise;
            ruido.enabled = true;
            ruido.strength = 0.15f;
            ruido.frequency = 0.3f;

            ParticleSystem.ColorOverLifetimeModule cor = particulas.colorOverLifetime;
            cor.enabled = true;
            var gradiente = new Gradient();
            gradiente.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            cor.color = gradiente;

            var desenho = objeto.GetComponent<ParticleSystemRenderer>();
            desenho.renderMode = ParticleSystemRenderMode.Billboard;
            desenho.shadowCastingMode = ShadowCastingMode.Off;
            desenho.receiveShadows = false;
            desenho.sharedMaterial = MaterialChuva(); // mesma bolinha macia transparente
            return particulas;
        }

        private static Material MaterialChuva()
        {
            const string caminho = Raiz + "/Materiais/Chuva.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(material, caminho);
            }
            // Transparente com mistura por alfa; textura de bolinha macia esticada = risco com pontas suaves.
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Texturas do mar (P2-01/P2-02): normais das marolas e ruído da espuma, geradas se faltarem.</summary>
        private static void LigarTexturasAgua(Material oceano)
        {
            const string normais = Raiz + "/Texturas/AguaNormais.png";
            const string espuma = Raiz + "/Texturas/AguaEspuma.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(normais) == null || AssetDatabase.LoadAssetAtPath<Texture2D>(espuma) == null)
                GerarTexturasAgua.Gerar();
            if (oceano.shader != Shader.Find("Jogo/Oceano")) oceano.shader = Shader.Find("Jogo/Oceano");
            oceano.SetTexture("_TexturaNormais", AssetDatabase.LoadAssetAtPath<Texture2D>(normais));
            oceano.SetTexture("_TexturaEspuma", AssetDatabase.LoadAssetAtPath<Texture2D>(espuma));
            // Valores do visual ficam aqui (o material antigo guardava os do shader velho).
            oceano.SetFloat("_InicioEspuma", 0.8f);
            oceano.SetFloat("_ForcaEspumaCrista", 0.45f);
            oceano.SetFloat("_ForcaEspumaContato", 0.65f);
            oceano.SetFloat("_EscalaEspuma", 0.3f); // renda mais fina (ajuste do Arthur)
            oceano.SetFloat("_ForcaDetalhe", 0.45f);
            oceano.SetFloat("_Brilho", 0.9f);
            oceano.SetColor("_CorEspuma", new Color(0.96f, 1f, 1f));
            EditorUtility.SetDirty(oceano);
        }

        /// <summary>Material do céu (P1-01): shader Jogo/Ceu com a textura de ruído das nuvens.</summary>
        private static Material ObterMaterialCeu()
        {
            Shader shaderCeu = Shader.Find("Jogo/Ceu");
            if (shaderCeu == null)
            {
                Debug.LogError("[MontarCena] Não achei o shader 'Jogo/Ceu': o céu fica de cor lisa.");
                return null;
            }
            const string caminhoNuvens = Raiz + "/Texturas/Nuvens.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(caminhoNuvens) == null) GerarTexturaNuvens.Gerar();
            Material ceu = ObterMaterial(Raiz + "/Materiais/Ceu.mat", shaderCeu, null);
            if (ceu.shader != shaderCeu) ceu.shader = shaderCeu;
            ceu.SetTexture("_TexturaNuvens", AssetDatabase.LoadAssetAtPath<Texture2D>(caminhoNuvens));
            EditorUtility.SetDirty(ceu);
            return ceu;
        }

        /// <summary>
        /// Perfil de pós-processamento (P1-05), sempre reescrito daqui (o código é a fonte):
        /// tonemapping neutro, um pouco mais de contraste e cor, bloom leve (só no Alto) e vinheta sutil.
        /// </summary>
        private static VolumeProfile ObterPerfilPos()
        {
            const string caminho = Raiz + "/Configuracoes/PosProcessamento.asset";
            var perfil = AssetDatabase.LoadAssetAtPath<VolumeProfile>(caminho);
            if (perfil == null)
            {
                perfil = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(perfil, caminho);
            }

            // Sem tonemapping: o neutro comprimia e lavava as cores pintadas (testado em 22/11).
            Tonemapping tonemapping = ObterEfeito<Tonemapping>(perfil);
            tonemapping.mode.Override(TonemappingMode.None);

            ColorAdjustments cor = ObterEfeito<ColorAdjustments>(perfil);
            cor.postExposure.Override(0f);
            cor.contrast.Override(8f);
            cor.saturation.Override(8f);

            Bloom bloom = ObterEfeito<Bloom>(perfil);
            // Limiar alto: só o que passa de branco (sol, relâmpago) brilha. Com 1,05 o céu claro inteiro
            // entrava no bloom e espalhava uma névoa clara por cima do mar (mar leitoso, 22/11).
            bloom.threshold.Override(1.5f);
            bloom.intensity.Override(0.3f);
            bloom.scatter.Override(0.5f);
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(4);

            Vignette vinheta = ObterEfeito<Vignette>(perfil);
            vinheta.intensity.Override(0.16f);
            vinheta.smoothness.Override(0.45f);
            vinheta.color.Override(new Color(0.05f, 0.08f, 0.2f)); // azul-escuro, não preto

            EditorUtility.SetDirty(perfil);
            AssetDatabase.SaveAssets();
            return perfil;
        }

        private static T ObterEfeito<T>(VolumeProfile perfil) where T : VolumeComponent
        {
            if (!perfil.TryGet(out T efeito))
            {
                efeito = perfil.Add<T>(true);
                efeito.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(efeito, perfil);
            }
            efeito.active = true;
            EditorUtility.SetDirty(efeito);
            return efeito;
        }

        private static void ConfigurarAmbiente(Material ceu)
        {
            RenderSettings.skybox = ceu;
            // Sem reflexo do céu nos materiais: o céu só tem cor com o jogo rodando (variáveis globais),
            // então o reflexo "assado" na cena sairia escuro e sujava as cores (prints marrons).
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.84f, 0.96f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.74f, 0.82f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.42f, 0.5f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = CorCeu;
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 118f;
        }

        private static void CriarPrefabFundacao(Material madeira, Material madeiraClara, Material madeiraEscura)
        {
            // Versão com "Base" (P2-08): se o prefab antigo (sem base) existir, refaz.
            GameObject existente = AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoFundacao);
            if (existente != null && existente.transform.Find("Base") != null) return;
            if (existente != null) AssetDatabase.DeleteAsset(CaminhoFundacao);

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
            // Base inteiriça embaixo das tábuas (P2-08): as frestas de 3 cm entre as tábuas e entre as
            // células deixavam ver o céu ou o mar através da jangada (a "linha de emenda" da vista 04).
            CriarCubo("Base", raiz.transform, new Vector3(0f, -0.115f, 0f), new Vector3(t, 0.03f, t), madeiraEscura);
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
            if (material != null)
            {
                // Material antigo com outro shader (ex.: URP Lit antes do P3): passa para o shader pedido
                // mantendo a cor.
                if (material.shader != shader && shader != null && shader.name == "Jogo/Toon")
                {
                    Color corAntiga = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white;
                    material.shader = shader;
                    material.SetColor("_BaseColor", cor ?? corAntiga);
                    EditorUtility.SetDirty(material);
                }
                return material;
            }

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
