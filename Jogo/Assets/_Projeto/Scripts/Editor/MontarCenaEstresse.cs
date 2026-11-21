using Jogo.Core;
using Jogo.Qualidade;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Monta a cena de estresse (C0-07) a partir da cena do jogo: abre a Mar.unity, desliga o save,
    /// acrescenta a chuva PROVISÓRIA (partículas presas ao jogador) e o componente CenaEstresse
    /// (jangada 10×10, 2 andares, 60 entulhos, ilha à vista) e salva como Estresse.unity.
    /// A Mar.unity não muda.
    ///
    /// - No editor: menu Jogo > Montar cena de estresse.
    /// - Pelo terminal: ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.MontarCenaEstresse.Montar
    /// - APK com só esta cena: ferramentas\gerar-apk.ps1 -Estresse
    /// </summary>
    public static class MontarCenaEstresse
    {
        private const string CenaJogo = "Assets/_Projeto/Cenas/Mar.unity";
        public const string CaminhoCena = "Assets/_Projeto/Cenas/Estresse.unity";
        private const string CaminhoMaterialChuva = "Assets/_Projeto/Materiais/ChuvaProvisoria.mat";
        private const string Marca = "[MontarCenaEstresse]";

        [MenuItem("Jogo/Montar cena de estresse", priority = 1)]
        public static void MontarMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Montar();
        }

        public static void Montar()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CenaJogo) == null)
            {
                Debug.LogError($"{Marca} Falta a cena do jogo ({CenaJogo}). Rode antes Jogo > Montar cena do jogo.");
                return;
            }
            Scene cena = EditorSceneManager.OpenScene(CenaJogo, OpenSceneMode.Single);

            Partida partida = Object.FindAnyObjectByType<Partida>();
            if (partida == null)
            {
                Debug.LogError($"{Marca} A cena do jogo não tem Partida.");
                return;
            }
            var dados = new SerializedObject(partida);
            dados.FindProperty("usarSave").boolValue = false; // nunca mexe no save do jogador
            dados.ApplyModifiedPropertiesWithoutUndo();

            Camera camera = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            if (camera == null)
            {
                Debug.LogError($"{Marca} A cena do jogo não tem câmera.");
                return;
            }
            // Presa ao corpo do jogador (que só gira para os lados), não à cabeça (que olha para cima e para baixo).
            Transform suporte = camera.transform.parent != null ? camera.transform.parent : camera.transform;
            CriarChuva(suporte);

            new GameObject("CenaEstresse").AddComponent<CenaEstresse>();

            EditorSceneManager.SaveScene(cena, CaminhoCena); // "salvar como": a Mar.unity fica igual
            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Cena salva em {CaminhoCena}");
        }

        /// <summary>Chuva PROVISÓRIA (a de verdade vem com o clima, C9): partículas esticadas caindo.</summary>
        private static void CriarChuva(Transform suporte)
        {
            var objeto = new GameObject("Chuva provisória");
            objeto.transform.SetParent(suporte, false);
            objeto.transform.localPosition = new Vector3(0f, 9f, 4f);

            var particulas = objeto.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule principal = particulas.main;
            principal.loop = true;
            principal.playOnAwake = true;
            principal.startLifetime = 0.9f;
            principal.startSpeed = 0f;
            principal.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.04f);
            principal.startColor = new Color(0.85f, 0.92f, 1f, 0.45f);
            principal.maxParticles = 1500;
            principal.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emissao = particulas.emission;
            emissao.rateOverTime = 1200f;

            ParticleSystem.ShapeModule forma = particulas.shape;
            forma.shapeType = ParticleSystemShapeType.Box;
            forma.scale = new Vector3(30f, 0.1f, 30f);

            ParticleSystem.VelocityOverLifetimeModule velocidade = particulas.velocityOverLifetime;
            velocidade.enabled = true;
            velocidade.space = ParticleSystemSimulationSpace.World;
            velocidade.x = new ParticleSystem.MinMaxCurve(-1.5f);
            velocidade.y = new ParticleSystem.MinMaxCurve(-20f);
            velocidade.z = new ParticleSystem.MinMaxCurve(0f);

            var desenho = objeto.GetComponent<ParticleSystemRenderer>();
            desenho.renderMode = ParticleSystemRenderMode.Stretch;
            desenho.lengthScale = 1f;
            desenho.velocityScale = 0.05f;
            desenho.shadowCastingMode = ShadowCastingMode.Off;
            desenho.receiveShadows = false;
            desenho.sharedMaterial = MaterialChuva();
        }

        private static Material MaterialChuva()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMaterialChuva);
            if (material != null) return material;

            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            // Transparente com mistura por alfa (gotas clarinhas).
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetColor("_BaseColor", Color.white);
            AssetDatabase.CreateAsset(material, CaminhoMaterialChuva);
            return material;
        }
    }
}
