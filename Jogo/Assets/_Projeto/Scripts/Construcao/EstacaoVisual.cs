using Jogo.Core;
using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>
    /// Anima as partes de uma estação conforme os dados: a planta da horta cresce,
    /// a vela aparece quando içada e gira, a bandeirinha mostra o vento.
    /// </summary>
    public class EstacaoVisual : MonoBehaviour
    {
        private DadosEstacao dados;
        private Jangada jangada;
        private Transform broto;
        private Transform giratorio;
        private GameObject pano;
        private Transform bandeira;
        // Farol de Resgate (E12): a lâmpada gira e acende só ligada.
        private Transform lampada;
        private Renderer lampadaRender;
        private Material[] matsLigado, matsDesligado;
        private bool lampadaLigada = true;

        public void Configurar(DadosEstacao estacao, Jangada dona)
        {
            dados = estacao;
            jangada = dona;
            broto = transform.Find("Broto");
            giratorio = transform.Find("Giratorio");
            pano = giratorio != null ? giratorio.Find("Pano")?.gameObject : null;
            bandeira = transform.Find("Mastro/Bandeira");
            lampada = transform.Find("Lampada");
            if (lampada != null)
            {
                lampadaRender = lampada.GetComponentInChildren<Renderer>();
                if (lampadaRender != null && lampadaRender.sharedMaterials.Length >= 2)
                {
                    matsLigado = lampadaRender.sharedMaterials; // [0] cor de vértice, [1] emissivo
                    matsDesligado = new[] { matsLigado[0], matsLigado[0] };
                }
            }
        }

        private void Update()
        {
            if (dados == null) return;

            if (broto != null)
            {
                float crescimento = 0f;
                if (dados.Pronta) crescimento = 1f;
                else if (dados.Ocupada) crescimento = Mathf.Lerp(0.15f, 0.85f, 1f - dados.tempoRestante / Mathf.Max(1f, Balanceamento.Atual.tempoHorta));
                broto.gameObject.SetActive(crescimento > 0f);
                broto.localScale = Vector3.one * crescimento;
            }

            float rumoJangada = jangada.transform.eulerAngles.y;
            if (giratorio != null)
            {
                giratorio.localRotation = Quaternion.Euler(0f, dados.angulo - rumoJangada, 0f);
                if (pano != null) pano.SetActive(dados.ativa);
            }

            if (lampada != null)
            {
                if (dados.ativa) lampada.Rotate(0f, 45f * Time.deltaTime, 0f, Space.Self);
                if (matsLigado != null && lampadaLigada != dados.ativa)
                {
                    lampadaLigada = dados.ativa;
                    lampadaRender.sharedMaterials = dados.ativa ? matsLigado : matsDesligado; // só ao trocar
                }
            }

            if (bandeira != null && Partida.Instancia != null)
            {
                Vector3 vento = Partida.Instancia.Vento;
                float anguloVento = Mathf.Atan2(vento.x, vento.z) * Mathf.Rad2Deg;
                bandeira.localRotation = Quaternion.Euler(0f, anguloVento - rumoJangada, 0f);
            }
        }
    }
}
