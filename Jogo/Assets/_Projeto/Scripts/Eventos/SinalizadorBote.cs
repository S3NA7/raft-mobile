using Jogo.Efeitos;
using UnityEngine;

namespace Jogo.Eventos
{
    /// <summary>
    /// Luz de sinalização piscante no bote de resgate do final (M2-03):
    /// núcleo emissivo + halo aditivo billboard com piscada dupla náutica, visível a 120 m à noite
    /// mesmo nos perfis Médio/Baixo (sem bloom e sem Light dinâmico). Zero alocação por quadro.
    /// </summary>
    public sealed class SinalizadorBote : MonoBehaviour
    {
        private const float DuracaoCiclo = 1.45f;

        private static readonly Vector3 PosicaoLocalLuz = new Vector3(0f, 1.45f, 0.95f);
        private static readonly Color CorNucleoApagado = new Color(0.55f, 0.22f, 0.08f, 1f);
        private static readonly Color CorNucleoAceso = new Color(1.00f, 0.88f, 0.48f, 1f);
        private static readonly Color CorHalo = new Color(1.00f, 0.74f, 0.28f, 1f);

        private Transform halo;
        private MeshRenderer rendNucleo;
        private MeshRenderer rendHalo;
        private MaterialPropertyBlock bloco;
        private float fase;
        private bool montado;

        /// <summary>Garante a luz de sinalização no bote recém-instanciado pelo DiretorFinal.</summary>
        public static void Anexar(Transform bote)
        {
            if (bote == null) return;
            if (bote.GetComponent<SinalizadorBote>() == null)
                bote.gameObject.AddComponent<SinalizadorBote>();
        }

        private void Awake()
        {
            GarantirVisual();
        }

        private void GarantirVisual()
        {
            if (montado) return;
            montado = true;
            bloco = new MaterialPropertyBlock();

            var suporte = new GameObject("LuzSinalizacaoBote").transform;
            suporte.SetParent(transform, false);
            suporte.localPosition = PosicaoLocalLuz;

            var nucleoObj = new GameObject("Nucleo");
            nucleoObj.transform.SetParent(suporte, false);
            nucleoObj.transform.localScale = Vector3.one * 0.26f;
            nucleoObj.AddComponent<MeshFilter>().sharedMesh = RecursosEfeitos.MalhaOctaedro();
            rendNucleo = nucleoObj.AddComponent<MeshRenderer>();
            RecursosEfeitos.ConfigurarRendererBarato(rendNucleo, RecursosEfeitos.ObterMaterialEmissivo());

            var haloObj = new GameObject("Halo");
            haloObj.transform.SetParent(suporte, false);
            haloObj.AddComponent<MeshFilter>().sharedMesh = RecursosEfeitos.MalhaQuadBillboard();
            rendHalo = haloObj.AddComponent<MeshRenderer>();
            RecursosEfeitos.ConfigurarRendererBarato(rendHalo, RecursosEfeitos.ObterMaterialParticulaAditiva());
            halo = haloObj.transform;
        }

        private void Update()
        {
            if (!montado) return;

            fase = Mathf.Repeat(fase + Time.deltaTime, DuracaoCiclo);

            // Piscada dupla náutica: flash 1 (0,00..0,24 s), pausa, flash 2 (0,34..0,58 s), repouso.
            float pulso = AvaliarFlash(fase, 0.00f, 0.24f);
            float pulso2 = AvaliarFlash(fase, 0.34f, 0.24f);
            float brilho = Mathf.Max(pulso, pulso2);

            if (rendNucleo != null)
            {
                Color corBase = Color.Lerp(CorNucleoApagado, CorNucleoAceso, brilho);
                Color corBrilho = Color.Lerp(CorNucleoAceso, Color.white, brilho);
                bloco.Clear();
                bloco.SetColor(RecursosEfeitos.IdCorBase, corBase);
                bloco.SetColor(RecursosEfeitos.IdCorBrilho, corBrilho);
                bloco.SetFloat(RecursosEfeitos.IdIntensidade, Mathf.Lerp(0.8f, 3.2f, brilho));
                rendNucleo.SetPropertyBlock(bloco);
            }

            if (halo != null && rendHalo != null)
            {
                Camera cam = RecursosEfeitos.ObterCameraPrincipal();
                if (cam != null) halo.rotation = cam.transform.rotation;

                float escala = Mathf.Lerp(0.55f, 4.2f, brilho);
                halo.localScale = new Vector3(escala, escala, 1f);

                Color cHalo = new Color(CorHalo.r, CorHalo.g, CorHalo.b, Mathf.Lerp(0.14f, 0.92f, brilho));
                bloco.Clear();
                bloco.SetColor(RecursosEfeitos.IdBaseColor, cHalo);
                bloco.SetColor(RecursosEfeitos.IdColor, cHalo);
                rendHalo.SetPropertyBlock(bloco);
            }
        }

        private static float AvaliarFlash(float t, float inicio, float duracao)
        {
            if (t < inicio || t > inicio + duracao) return 0f;
            float u = (t - inicio) / duracao;
            float s = Mathf.Sin(u * Mathf.PI);
            return s * s;
        }
    }
}
