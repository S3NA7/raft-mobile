using UnityEngine;
using Jogo.Combate;
using Jogo.Interacao;

namespace Jogo.Construcao
{
    /// <summary>Marca um objeto da cena como peça da jangada (fundação ou estação), para mirar e interagir.</summary>
    public class PecaJangada : MonoBehaviour, IDanificavel, IInteragivel
    {
        public Jangada Jangada { get; private set; }
        public Vector2Int Celula { get; private set; }
        public bool EhEstacao { get; private set; }
        public int Andar { get; private set; }

        private Collider[] colisores;
        public int Prioridade => EhEstacao ? 20 : 10;
        public bool PodeInteragir(in ContextoInteracao contexto) => isActiveAndEnabled &&
            contexto.capacidades != null && Jangada != null && Rotulo(contexto) != null;
        public string Rotulo(in ContextoInteracao contexto) => Jangada != null && contexto.capacidades != null
            ? Jangada.RotuloInteracao(Celula, EhEstacao, contexto, Andar) : null;
        public ResultadoInteracao Interagir(in ContextoInteracao contexto) => PodeInteragir(contexto)
            ? Jangada.Interagir(Celula, EhEstacao, contexto, Andar) : ResultadoInteracao.Indisponivel;
        private void OnEnable() { if (colisores != null) RegistroInteracao.Registrar(this, colisores); }
        private void OnDisable() => RegistroInteracao.Remover(colisores);

        public Faccao Faccao => Faccao.Jangada;
        public bool Vivo => !EhEstacao && Jangada != null && Jangada.VidaDaFundacao(Celula)?.Vivo == true;
        public void ReceberDano(in Dano dano) { if (!EhEstacao) Jangada?.DanificarFundacao(Celula, dano); }

        public void Configurar(Jangada jangada, Vector2Int celula, bool ehEstacao, int andar = 0)
        {
            Andar = andar;
            Jangada = jangada;
            Celula = celula;
            EhEstacao = ehEstacao;
            RegistroInteracao.Remover(colisores);
            colisores = GetComponentsInChildren<Collider>(true);
            if (isActiveAndEnabled) RegistroInteracao.Registrar(this, colisores);
        }
    }
}
