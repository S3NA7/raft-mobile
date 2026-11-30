using System;
using Jogo.Core;
using Jogo.Interacao;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>Somente no corpo remoto. Sem rede: o alvo é fornecido pela raiz de composição.</summary>
    [DisallowMultipleComponent]
    public sealed class InteracaoReviver : MonoBehaviour, IInteragivel, IUsuarioItem
    {
        private IJogadorAlvo alvo;
        private IAlvoRevivivel revivivel;
        private ConfiguracaoCoop configuracao;
        private EfeitoReviver efeito;
        private string rotulo;
        private bool interagindo, concluiu;

        public int Prioridade => configuracao != null ? configuracao.prioridadeReviver : 0;

        private void Awake() => Preparar();
        private void OnEnable() { Preparar(); AtualizarRegistro(); }
        private void OnDisable() => RegistroInteracao.RemoverCone(this);
        private void OnDestroy() => RegistroInteracao.RemoverCone(this);

        public void Configurar(IJogadorAlvo alvo, IAlvoRevivivel revivivel)
        {
            Preparar();
            this.alvo = alvo;
            this.revivivel = revivivel;
            AtualizarRegistro();
        }

        /// <summary>Permite fornecer definições e alvos falsos sem criar uma Partida nem carregar save.</summary>
        public void Configurar(IJogadorAlvo alvo, IAlvoRevivivel revivivel,
            ConfiguracaoCoop configuracao, EfeitoReviver efeito)
        {
            this.configuracao = configuracao;
            this.efeito = efeito;
            rotulo = Textos.T("interacao.reviver");
            this.alvo = alvo;
            this.revivivel = revivivel;
            AtualizarRegistro();
        }

        private void Preparar()
        {
            if (configuracao == null) configuracao = ConfiguracaoCoop.Atual;
            if (efeito == null)
            {
                ItemDefinicao kit = BancoItens.Item(Partida.IdKitReviver);
                if (kit != null && kit.efeitos != null)
                    for (int i = 0; i < kit.efeitos.Length; i++)
                        if (kit.efeitos[i] is EfeitoReviver encontrado) { efeito = encontrado; break; }
            }
            rotulo = Textos.T("interacao.reviver");
        }

        private void AtualizarRegistro()
        {
            RegistroInteracao.RemoverCone(this);
            if (isActiveAndEnabled && Existe(alvo) && Existe(revivivel) && !alvo.Local)
                RegistroInteracao.RegistrarCone(this, transform);
        }

        private static bool Existe(object valor) => valor != null &&
            (!(valor is UnityEngine.Object objeto) || objeto != null);

        private bool PodeReviverAgora()
        {
            if (!isActiveAndEnabled || configuracao == null || efeito == null ||
                !Existe(alvo) || !Existe(revivivel) || alvo.Local ||
                RegistroJogadores.Contar < 2 || RegistroJogadores.Contar > 4 ||
                !ReferenceEquals(RegistroJogadores.PorId(alvo.IdJogador), alvo)) return false;
            float fracao = efeito.fracaoVida;
            return !float.IsNaN(fracao) && fracao > 0f && fracao <= 1f &&
                LogicaReviver.PodeReviver(RegistroJogadores.Local, alvo, revivivel, configuracao.distanciaReviver);
        }

        public bool PodeInteragir(in ContextoInteracao contexto) =>
            !float.IsNaN(contexto.distancia) && !float.IsInfinity(contexto.distancia) &&
            contexto.distancia >= 0f && PodeReviverAgora() && contexto.distancia <= configuracao.distanciaReviver;

        // O catálogo foi preparado fora das consultas feitas a cada quadro.
        public string Rotulo(in ContextoInteracao contexto) => rotulo;

        public ResultadoInteracao Interagir(in ContextoInteracao contexto)
        {
            if (interagindo || !PodeInteragir(contexto)) return ResultadoInteracao.Indisponivel;
            interagindo = true;
            concluiu = false;
            try
            {
                // GDD §13: mesmo efeito sobre outro alvo; não determina gasto de kit no co-op.
                if (efeito.PodeAplicar(this, Partida.IdKitReviver)) efeito.Aplicar(this, Partida.IdKitReviver);
                return concluiu ? ResultadoInteracao.Concluida : ResultadoInteracao.Indisponivel;
            }
            finally { interagindo = false; }
        }

        bool IUsuarioItem.Caido => PodeReviverAgora();
        void IUsuarioItem.Reviver(float fracaoVida)
        {
            if (interagindo && PodeReviverAgora())
                concluiu = LogicaReviver.TentarReviver(RegistroJogadores.Local, alvo, revivivel,
                    configuracao.distanciaReviver, fracaoVida);
        }

        // Adaptador restrito ao EfeitoReviver; não é um segundo inventário ou jogador.
        bool IUsuarioItem.PodeEquipar(string id) => false;
        bool IUsuarioItem.ConheceReceita(string id) => false;
        bool IUsuarioItem.PodeAmpliarMochila(int espacos) => false;
        void IUsuarioItem.Nutrir(float fome, float sede) => throw new NotSupportedException();
        void IUsuarioItem.Curar(float valor) => throw new NotSupportedException();
        void IUsuarioItem.AprenderReceita(string id) => throw new NotSupportedException();
        void IUsuarioItem.Equipar(string id) => throw new NotSupportedException();
        void IUsuarioItem.AmpliarMochila(int espacos) => throw new NotSupportedException();
    }
}
