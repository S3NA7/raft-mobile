using UnityEngine;
namespace Jogo.Combate
{
    public enum TipoDano { Corte, Perfuracao, Impacto, Explosao, Fogo, Mordida, Calor, Fome, Sede, Afogamento }
    public enum Faccao { Jogador, Jangada, Fauna, Piratas, Neutro }
    public readonly struct Dano
    {
        public readonly float valor;
        public readonly TipoDano tipo;
        public readonly Faccao origem;
        public readonly string atacanteId;
        public readonly Vector3 ponto, direcao;
        public bool Continuo => tipo == TipoDano.Fome || tipo == TipoDano.Sede || tipo == TipoDano.Calor || tipo == TipoDano.Afogamento;
        public Dano(float valor, TipoDano tipo, Faccao origem, string atacanteId = null,
            Vector3 ponto = default, Vector3 direcao = default)
        {
            this.valor = valor; this.tipo = tipo; this.origem = origem; this.atacanteId = atacanteId;
            this.ponto = ponto; this.direcao = direcao;
        }
    }
    public interface IDanificavel
    {
        Faccao Faccao { get; }
        bool Vivo { get; }
        void ReceberDano(in Dano dano);
    }
    public static class Aliancas
    {
        public static bool Aliados(Faccao a, Faccao b) => a != Faccao.Neutro && b != Faccao.Neutro &&
            (a == b || ((a == Faccao.Jogador || a == Faccao.Jangada) && (b == Faccao.Jogador || b == Faccao.Jangada)));
    }
}
