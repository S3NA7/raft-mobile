using System;
using Jogo.Audio;
using Jogo.Combate;
using UnityEngine;

namespace Jogo.Inimigos.Piratas
{
    public enum TipoPontoFraco { Canhao, Mastro, Leme }

    /// <summary>
    /// Ponto fraco do navio pirata (GDD 11.3): canhão, mastro ou leme.
    /// Usa <see cref="Vida"/> (IDanificavel, Faccao.Piratas) para integrar com armas, mira assistida e
    /// barra de vida do alvo. Ao zerar a vida, troca para o modelo quebrado e avisa o <see cref="NavioPirata"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Vida))]
    public sealed class PontoFracoNavio : MonoBehaviour
    {
        [SerializeField] private TipoPontoFraco tipo = TipoPontoFraco.Canhao;
        [SerializeField] private int indice;
        [SerializeField] private GameObject visualInteiro;
        [SerializeField] private GameObject visualQuebrado;
        [SerializeField] private GameObject[] extrasDesligarAoQuebrar = new GameObject[0];
        [SerializeField] private GameObject[] extrasLigarAoQuebrar = new GameObject[0];
        [SerializeField] private Collider[] colisoresAlvo = new Collider[0];

        private Vida vida;
        private Action<PontoFracoNavio, Dano> aoFerir;
        private Action<PontoFracoNavio> aoQuebrar;
        private bool inscrito;

        public TipoPontoFraco Tipo => tipo;
        public int Indice => indice;
        public float VidaAtual => vida != null ? vida.Atual : 0f;
        public float VidaMaxima => vida != null ? vida.Maximo : 0f;
        public bool Vivo => vida != null && vida.Vivo;

        /// <summary>Usado pelo editor MontarNavio para ligar as referências do prefab.</summary>
        public void ConfigurarPrefab(
            TipoPontoFraco novoTipo,
            int novoIndice,
            GameObject inteiro,
            GameObject quebrado,
            Collider[] colisores,
            GameObject[] desligarExtras = null,
            GameObject[] ligarExtras = null)
        {
            tipo = novoTipo;
            indice = novoIndice;
            visualInteiro = inteiro;
            visualQuebrado = quebrado;
            colisoresAlvo = colisores ?? new Collider[0];
            extrasDesligarAoQuebrar = desligarExtras ?? new GameObject[0];
            extrasLigarAoQuebrar = ligarExtras ?? new GameObject[0];
        }

        /// <summary>Inicializa (ou restaura do save) a vida e os visuais deste ponto fraco.</summary>
        public void Inicializar(float vidaMaxima, float vidaInicial, Action<PontoFracoNavio, Dano> callbackFerir, Action<PontoFracoNavio> callbackQuebrar)
        {
            if (vida == null) vida = GetComponent<Vida>();
            Desinscrever();

            aoFerir = callbackFerir;
            aoQuebrar = callbackQuebrar;

            float max = Mathf.Max(1f, vidaMaxima);
            float atual = Mathf.Clamp(vidaInicial, 0f, max);
            var estado = new EstadoVida(max, atual, Faccao.Piratas);
            vida.Configurar(estado);
            vida.Ferida += AoFerirVida;
            vida.Morreu += AoMorrerVida;
            inscrito = true;

            AplicarVisual(atual > 0f);
        }

        /// <summary>Menu de depuração ("Render navio"): destrói o ponto fraco na hora.</summary>
        public void ForcarDestruir()
        {
            if (!Vivo) return;
            vida.ReceberDano(new Dano(vida.Maximo + 10f, TipoDano.Explosao, Faccao.Jogador, "depuracao", transform.position));
        }

        private void AoFerirVida(Dano dano)
        {
            aoFerir?.Invoke(this, dano);
        }

        private void AoMorrerVida(Dano dano)
        {
            AplicarVisual(false);
            SistemaAudio.Tocar("madeira_quebra", transform.position);
            PoolPiratas.EmitirFumaca(transform.position + Vector3.up * 0.6f);
            aoQuebrar?.Invoke(this);
        }

        private void AplicarVisual(bool inteiro)
        {
            if (visualInteiro != null) visualInteiro.SetActive(inteiro);
            if (visualQuebrado != null) visualQuebrado.SetActive(!inteiro);

            for (int i = 0; i < extrasDesligarAoQuebrar.Length; i++)
                if (extrasDesligarAoQuebrar[i] != null) extrasDesligarAoQuebrar[i].SetActive(inteiro);

            for (int i = 0; i < extrasLigarAoQuebrar.Length; i++)
                if (extrasLigarAoQuebrar[i] != null) extrasLigarAoQuebrar[i].SetActive(!inteiro);

            for (int i = 0; i < colisoresAlvo.Length; i++)
                if (colisoresAlvo[i] != null) colisoresAlvo[i].enabled = inteiro;
        }

        private void Desinscrever()
        {
            if (!inscrito || vida == null) return;
            vida.Ferida -= AoFerirVida;
            vida.Morreu -= AoMorrerVida;
            inscrito = false;
        }

        private void OnDestroy() => Desinscrever();
    }
}
