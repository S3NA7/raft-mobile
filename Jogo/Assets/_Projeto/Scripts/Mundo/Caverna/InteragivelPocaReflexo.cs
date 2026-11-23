using Jogo.Core;
using Jogo.Interacao;
using UnityEngine;

namespace Jogo.Mundo.Caverna
{
    /// <summary>
    /// Interação leve na poça d'água do salão principal da Ilha Caverna:
    /// ao olhar para o reflexo e tocar em Usar, mostra em texto curto a sequência das cores
    /// dos 4 braseiros (Ciano > Âmbar > Lilás > Verde), reforçando a leitura visual no celular.
    /// </summary>
    public class InteragivelPocaReflexo : MonoBehaviour, IInteragivel
    {
        [SerializeField] private int prioridade = 15;
        [SerializeField] private string chaveRotulo = "caverna.observar_reflexo";
        [SerializeField] private string chaveMensagem = "caverna.reflexo_ordem";

        private string rotuloCache;
        private int versaoTextosCache = -1;

        public int Prioridade => prioridade;

        private void OnEnable() => RegistroInteracao.RegistrarCone(this, transform);
        private void OnDisable() => RegistroInteracao.RemoverCone(this);

        public bool PodeInteragir(in ContextoInteracao contexto) => isActiveAndEnabled;

        public string Rotulo(in ContextoInteracao contexto)
        {
            if (rotuloCache == null || versaoTextosCache != Textos.Versao)
            {
                versaoTextosCache = Textos.Versao;
                rotuloCache = Textos.T(chaveRotulo);
            }
            return rotuloCache;
        }

        public ResultadoInteracao Interagir(in ContextoInteracao contexto)
        {
            Partida.Instancia?.Avisar(Textos.T(chaveMensagem));
            return ResultadoInteracao.Concluida;
        }
    }
}
