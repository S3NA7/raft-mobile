using Jogo.Combate;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Inimigos;
using Jogo.Jogador;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>
    /// M2-01 (medir-lixo.ps1 -Combate): durante a medição de lixo, o jogador ataca sem parar o tubarão parado na borda,
    /// alternando lança (golpes) e arco (carrega e solta), com acerto, flash, partículas, tremida e vibração de verdade.
    /// O tubarão volta à vida cheia a cada acerto (não morre nem renasce). Tudo no Update, sem corrotina e sem alocar,
    /// para o lixo medido ser só o do combate.
    /// </summary>
    public sealed class DisparosContinuos : MonoBehaviour
    {
        private const float DuracaoPorArma = 6f;

        private Partida partida;
        private JogadorControle jogador;
        private FerramentasJogador ferramentas;
        private Tubarao tubarao;
        private Vida vidaTubarao;
        private ArmaDefinicao lanca;
        private ArmaDefinicao arco;
        private Vector3 paraFora;
        private bool congelar;
        private bool usandoArco;
        private float relogioArma;
        private float relogioToque;
        private bool carregando;

        public int Ataques { get; private set; }
        public int Acertos { get; private set; }
        public bool Pronto { get; private set; }

        /// <summary>Prepara o combate; devolve o motivo se faltar algo (null = pronto).</summary>
        public string Iniciar()
        {
            partida = Partida.Instancia;
            Jangada jangada = FindAnyObjectByType<Jangada>();
            tubarao = FindAnyObjectByType<Tubarao>();
            jogador = FindAnyObjectByType<JogadorControle>();
            ferramentas = jogador != null ? jogador.GetComponent<FerramentasJogador>() : null;
            Arma arma = jogador != null ? jogador.GetComponent<Arma>() : null;
            vidaTubarao = tubarao != null ? tubarao.GetComponent<Vida>() : null;
            lanca = Definicao("lanca");
            arco = Definicao("arco");
            if (partida == null || jangada == null || tubarao == null || ferramentas == null || arma == null || lanca == null || arco == null)
                return "faltou Partida, Jangada, Tubarão, Ferramentas, Arma ou as armas lança/arco (rode MontarCombate)";

            partida.Invencivel = true;
            if (partida.Flutuacao != null) partida.Flutuacao.Ancorada = true;
            partida.Dar("lanca", 1);
            partida.Dar("arco", 1);
            partida.Dar("flecha", 999);
            arma.Acertou += _ =>
            {
                Acertos++;
                if (vidaTubarao != null) vidaTubarao.Restaurar(float.MaxValue);
            };

            // Na borda -X (na cena de estresse as estações ficam na borda direita), olhando para fora.
            Vector2Int melhor = default;
            int menorX = int.MaxValue;
            foreach (CelulaJangada c in jangada.Dados.celulas)
                if (c.x < menorX || (c.x == menorX && Mathf.Abs(c.z) < Mathf.Abs(melhor.y)))
                {
                    menorX = c.x;
                    melhor = new Vector2Int(c.x, c.z);
                }
            paraFora = -jangada.transform.right;
            paraFora.y = 0f;
            paraFora.Normalize();
            Vector3 pes = jangada.PosicaoLocal(melhor) + jangada.transform.InverseTransformDirection(paraFora) * (jangada.TamanhoCelula * 0.35f);
            jogador.Teleportar(jangada.transform.TransformPoint(pes), Quaternion.LookRotation(paraFora).eulerAngles.y);
            congelar = true;
            TrocarArma(false);
            Pronto = true;
            return null;
        }

        private void Update()
        {
            if (!Pronto) return;
            if (congelar)
            {
                jogador.enabled = false; // um quadro depois do teletransporte; a cabeça é mirada daqui
                congelar = false;
                return;
            }
            if (!tubarao.Vivo && vidaTubarao != null) vidaTubarao.Restaurar(float.MaxValue);

            float dt = Time.deltaTime;
            relogioArma -= dt;
            if (relogioArma <= 0f) TrocarArma(!usandoArco);

            Vector3 direcao = tubarao.transform.position - jogador.Cabeca.position;
            if (direcao.sqrMagnitude > 0.01f) jogador.Cabeca.rotation = Quaternion.LookRotation(direcao);

            bool apertou = false, segurando = false, soltou = false;
            relogioToque -= dt;
            if (relogioToque <= 0f)
            {
                if (!usandoArco)
                {
                    apertou = true;
                    Ataques++;
                    relogioToque = lanca.cadencia + 0.1f;
                }
                else if (!carregando)
                {
                    apertou = segurando = carregando = true;
                    relogioToque = arco.cargaCompleta + 0.05f;
                }
                else
                {
                    soltou = true;
                    carregando = false;
                    Ataques++;
                    relogioToque = Mathf.Max(arco.cadencia, 0.3f) + 0.6f;
                }
            }
            else if (usandoArco && carregando) segurando = true;
            Entrada.AcaoPrincipalApertou = apertou;
            Entrada.AcaoPrincipalSegurando = segurando;
            Entrada.AcaoPrincipalSoltou = soltou;
        }

        private void TrocarArma(bool paraArco)
        {
            usandoArco = paraArco;
            carregando = false;
            relogioArma = DuracaoPorArma;
            relogioToque = 0.3f;
            string id = paraArco ? "arco" : "lanca";
            if (!partida.Inventario.Tem(id)) partida.Dar(id, 1); // quebrou com o uso (V1-03): continua medindo combate
            ferramentas.Selecionar(id);
            // Tubarão parado na superfície: colado na borda para a lança, a 12 m para o arco.
            tubarao.enabled = false;
            Vector3 ponto = jogador.transform.position + paraFora * (paraArco ? 12f : 1.3f);
            if (Ondas.Instancia != null) ponto.y = Ondas.Instancia.AlturaEm(ponto) - 0.35f;
            tubarao.transform.position = ponto;
            Physics.SyncTransforms();
        }

        private static ArmaDefinicao Definicao(string id)
        {
            if (ConfiguracaoCombate.Atual == null) return null;
            foreach (ArmaDefinicao d in ConfiguracaoCombate.Atual.armas)
                if (d != null && d.itemId == id) return d;
            return null;
        }

        private void OnDestroy()
        {
            Entrada.AcaoPrincipalApertou = Entrada.AcaoPrincipalSegurando = Entrada.AcaoPrincipalSoltou = false;
        }
    }
}
