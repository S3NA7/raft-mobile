using Jogo.Core;
using Jogo.Interacao;
using UnityEngine;

namespace Jogo.Mundo.Savana
{
    /// <summary>
    /// Interação leve na pintura rupestre da Ilha Savana: ao usar, exibe em texto curto a sequência
    /// esculpida na laje (Sol → Lua → Onda), facilitando a leitura em telas pequenas de celular.
    /// </summary>
    public class InteragivelPinturaRupestre : MonoBehaviour, IInteragivel
    {
        [SerializeField] private int prioridade = 15;
        [SerializeField] private string chaveRotulo = "savana.ler_pintura";
        [SerializeField] private string chaveMensagem = "savana.pintura_ordem";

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
