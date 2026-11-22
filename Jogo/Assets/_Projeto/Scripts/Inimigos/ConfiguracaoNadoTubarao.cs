using UnityEngine;

namespace Jogo.Inimigos
{
    /// <summary>Ajustes visuais; não altera vida, dano ou os intervalos do Balanceamento.</summary>
    [CreateAssetMenu(fileName = "NadoTubarao", menuName = "Jogo/Nado do tubarão")]
    internal sealed class ConfiguracaoNadoTubarao : ScriptableObject
    {
        [SerializeField, Min(0f)] internal float margemPatrulha = 5f;
        [SerializeField, Min(0f)] internal float variacaoRaio = 1.1f;
        [SerializeField, Min(0f)] internal float variacaoVelocidade = 0.18f;
        [SerializeField, Min(0f)] internal float frequenciaPatrulha = 0.17f;
        [SerializeField] internal Vector2 intervaloTrocaSentido = new Vector2(22f, 38f);
        [SerializeField, Min(0.01f)] internal float suavidadeSentido = 0.8f;
        [SerializeField, Min(0f)] internal float margemCorpo = 1.85f;
        [SerializeField, Min(0f)] internal float margemInvestida = 0.95f;
        [SerializeField, Min(0f)] internal float margemCaca = 0.35f;
        [SerializeField, Min(0f)] internal float distanciaParadaCaca = 1.1f;
        [SerializeField, Min(0f)] internal float afastamentoBoca = 1.22f;
        [SerializeField, Min(0.5f)] internal float distanciaPreparacao = 4f;
        [SerializeField, Min(0.1f)] internal float aceleracaoInvestida = 4f;
        [SerializeField, Min(1f)] internal float tempoLimiteAproximacao = 8f;
        [SerializeField, Min(0.5f)] internal float profundidadeMergulho = 3.2f;
        [SerializeField, Min(0.1f)] internal float velocidadeVertical = 2.8f;
        [SerializeField, Min(0f)] internal float inclinacaoMergulho = 26f;
        [SerializeField, Min(0f)] internal float inclinacaoSubida = 12f;
        [SerializeField, Min(0.1f)] internal float duracaoRecuo = 1.6f;
        [SerializeField, Min(0.1f)] internal float multiplicadorFuga = 1.5f;
        [SerializeField, Min(0f)] internal float duracaoArrancadaFuga = 3f;
        [SerializeField, Min(0.1f)] internal float suavidadeDirecao = 5f;
        [SerializeField, Min(0.1f)] internal float suavidadeCorpo = 7f;
        [SerializeField, Min(0f)] internal float inclinacaoCurva = 22f;
        [SerializeField, Min(0f)] internal float fatorCurva = 0.22f;
        [SerializeField, Min(0.05f)] internal float distanciaAmostraOnda = 0.6f;
        [SerializeField, Min(0f)] internal float intensidadeParado = 0.06f;
        [SerializeField, Min(0f)] internal float intensidadeRapido = 1.4f;
        [SerializeField, Min(0f)] internal float velocidadeMinimaAtacando = 2.2f;
        [SerializeField, Min(0f)] internal float fasePorMetro = 1.56f;
        [SerializeField, Min(0f)] internal float frequenciaSacudida = 24f;
        [SerializeField, Min(0f)] internal float deslocamentoSacudida = 0.075f;
        [SerializeField, Min(0f)] internal float avancoSacudida = 0.045f;
        [SerializeField, Min(0f)] internal float giroSacudida = 7f;
        [SerializeField, Min(0.05f)] internal float duracaoSacudida = 0.55f;
        [SerializeField, Min(0.05f)] internal float duracaoRastro = 0.45f;
        [SerializeField, Min(0.01f)] internal float larguraRastro = 0.24f;
        [SerializeField, Min(0.01f)] internal float passoRastro = 0.12f;
        [SerializeField, Min(0f)] internal float alturaPontaBarbatana = 0.96f;
        [SerializeField] internal float posicaoZBarbatana = -0.2f;
        [SerializeField] internal float posicaoZRastro = -0.5f;
    }
}
