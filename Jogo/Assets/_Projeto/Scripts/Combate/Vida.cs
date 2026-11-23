using System;
using UnityEngine;
namespace Jogo.Combate
{
    /// <summary>Componente reutilizável. Compartilha o estado puro com quem guarda o save.</summary>
    public sealed class Vida : MonoBehaviour, IDanificavel
    {
        public EstadoVida Estado { get; private set; }
        public float Maximo => Estado?.Maximo ?? 0f;
        public float Atual => Estado?.Atual ?? 0f;
        public Faccao Faccao => Estado != null ? Estado.Faccao : Faccao.Neutro;
        public bool Vivo => Estado != null && Estado.Vivo;
        public bool Invencivel { get; set; }
        public event Action<Dano> Ferida;
        public event Action<Dano> Morreu;
        public event Action<float> Curada;
        public void Configurar(EstadoVida estado)
        {
            Desligar(); Estado = estado;
            Estado.Ferida += AoFerir; Estado.Morreu += AoMorrer; Estado.Curada += AoCurar;
            var alvo = GetComponent<AlvoCombate>() ?? gameObject.AddComponent<AlvoCombate>();
            alvo.Configurar(this);
        }
        public void ReceberDano(in Dano dano) { if (!Invencivel) Estado?.Receber(dano, Time.timeAsDouble); }
        public void Curar(float valor) => Estado?.Curar(valor);
        public void Restaurar(float valor) => Estado?.Restaurar(valor);
        private void AoFerir(Dano dano) => Ferida?.Invoke(dano);
        private void AoMorrer(Dano dano) => Morreu?.Invoke(dano);
        private void AoCurar(float valor) => Curada?.Invoke(valor);
        private void Desligar()
        {
            if (Estado == null) return;
            Estado.Ferida -= AoFerir; Estado.Morreu -= AoMorrer; Estado.Curada -= AoCurar;
        }
        private void OnDestroy() => Desligar();
    }
}
