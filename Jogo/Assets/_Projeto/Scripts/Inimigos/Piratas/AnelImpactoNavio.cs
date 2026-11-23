using Jogo.Construcao;
using Jogo.Mundo;
using Jogo.UI;
using UnityEngine;

namespace Jogo.Inimigos.Piratas
{
    /// <summary>
    /// Aviso visual de onde a bala do canhão pirata vai cair (GDD 0.2 e 11.2): anel simples do pool
    /// (sem decal), tingido de <see cref="TemaUI.Perigo"/> via MaterialPropertyBlock, crescendo durante os
    /// 2 s de aviso e acompanhando a peça mirada da jangada ou a altura da onda.
    /// </summary>
    public sealed class AnelImpactoNavio : MonoBehaviour
    {
        private static readonly int IdCorBase = Shader.PropertyToID("_CorBase");
        private static readonly int IdCorBrilho = Shader.PropertyToID("_CorBrilho");
        private static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");

        private Renderer[] desenhos;
        private MaterialPropertyBlock bloco;
        private Jangada jangadaAlvo;
        private Vector2Int celulaAlvo;
        private bool mirandoJangada;
        private Vector3 pontoAgua;
        private float raioFinal = 2.2f;
        private float progresso;

        /// <summary>Posição atual no mundo onde o impacto vai acontecer.</summary>
        public Vector3 PosicaoAlvo { get; private set; }

        private void Awake()
        {
            desenhos = GetComponentsInChildren<Renderer>(true);
            bloco = new MaterialPropertyBlock();
            AplicarCor(TemaUI.Perigo);
        }

        private void OnEnable() => OrigemFlutuante.Recentrou += AoRecentrar;
        private void OnDisable() => OrigemFlutuante.Recentrou -= AoRecentrar;

        private void AoRecentrar(Vector3 deslocamento)
        {
            pontoAgua += deslocamento;
            PosicaoAlvo += deslocamento;
        }

        /// <summary>Cola o anel em cima de uma fundação da jangada.</summary>
        public void MirarNaJangada(Jangada jangada, Vector2Int celula, float raio)
        {
            jangadaAlvo = jangada;
            celulaAlvo = celula;
            mirandoJangada = jangada != null;
            raioFinal = Mathf.Max(0.5f, raio);
            progresso = 0f;
            Atualizar(0f);
        }

        /// <summary>Cola o anel na superfície do mar (acompanha Ondas.AlturaEm).</summary>
        public void MirarNaAgua(Vector3 posicaoMundo, float raio)
        {
            jangadaAlvo = null;
            mirandoJangada = false;
            pontoAgua = new Vector3(posicaoMundo.x, 0f, posicaoMundo.z);
            raioFinal = Mathf.Max(0.5f, raio);
            progresso = 0f;
            Atualizar(0f);
        }

        /// <summary>Atualiza posição e escala conforme o progresso (0..1) dos 2 s de aviso.</summary>
        public void Atualizar(float novoProgresso)
        {
            progresso = Mathf.Clamp01(novoProgresso);

            if (mirandoJangada && jangadaAlvo != null && jangadaAlvo.Ocupada(celulaAlvo))
            {
                Vector3 basePeca = jangadaAlvo.PosicaoMundo(celulaAlvo);
                PosicaoAlvo = basePeca;
                transform.SetPositionAndRotation(
                    basePeca + jangadaAlvo.transform.up * 0.08f,
                    jangadaAlvo.transform.rotation);
            }
            else
            {
                // Se a peça foi destruída durante o aviso, cai para a água no último ponto conhecido.
                if (mirandoJangada)
                {
                    mirandoJangada = false;
                    pontoAgua = new Vector3(PosicaoAlvo.x, 0f, PosicaoAlvo.z);
                }
                Ondas ondas = Ondas.Instancia;
                float y = ondas != null ? ondas.AlturaEm(pontoAgua) : 0f;
                PosicaoAlvo = new Vector3(pontoAgua.x, y, pontoAgua.z);
                transform.SetPositionAndRotation(new Vector3(pontoAgua.x, y + 0.06f, pontoAgua.z), Quaternion.identity);
            }

            // O modelo AnelImpacto.fbx tem raio externo de 1,50 m: normaliza para o raio real do dano.
            const float RaioModeloAnel = 1.50f;
            float escala = Mathf.Lerp(0.30f, raioFinal / RaioModeloAnel, progresso);
            if (progresso > 0.72f) escala *= 1f + Mathf.Sin(progresso * 45f) * 0.06f;
            transform.localScale = new Vector3(escala, 1f, escala);
        }

        private void AplicarCor(Color cor)
        {
            if (desenhos == null || bloco == null) return;
            Color brilho = Color.Lerp(cor, Color.white, 0.35f);
            for (int i = 0; i < desenhos.Length; i++)
            {
                if (desenhos[i] == null) continue;
                desenhos[i].GetPropertyBlock(bloco);
                bloco.SetColor(IdCorBase, cor);
                bloco.SetColor(IdCorBrilho, brilho);
                bloco.SetColor(IdBaseColor, cor);
                desenhos[i].SetPropertyBlock(bloco);
            }
        }
    }
}
