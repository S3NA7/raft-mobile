using System.Collections.Generic;
using UnityEngine;
namespace Jogo.Interacao
{
    /// <summary>Índice montado ao criar/ativar objetos. Nenhuma busca de componentes na seleção por quadro.</summary>
    public static class RegistroInteracao
    {
        public readonly struct AlvoCone
        {
            public readonly IInteragivel alvo;
            public readonly Transform ponto;
            public AlvoCone(IInteragivel alvo, Transform ponto) { this.alvo = alvo; this.ponto = ponto; }
        }
        public static readonly List<AlvoCone> Cone = new List<AlvoCone>();
        private static readonly Dictionary<Collider, IInteragivel> porColisor = new Dictionary<Collider, IInteragivel>();
        public static void RegistrarCone(IInteragivel alvo, Transform ponto) { RemoverCone(alvo); Cone.Add(new AlvoCone(alvo, ponto)); }
        public static void RemoverCone(IInteragivel alvo)
        { for (int i = Cone.Count - 1; i >= 0; i--) if (ReferenceEquals(Cone[i].alvo, alvo)) Cone.RemoveAt(i); }
        public static void Registrar(IInteragivel alvo, Collider[] colisores)
        { foreach (var colisor in colisores) porColisor[colisor] = alvo; }
        public static void Remover(Collider[] colisores)
        { if (colisores != null) foreach (var colisor in colisores) porColisor.Remove(colisor); }
        public static bool Tentar(Collider colisor, out IInteragivel alvo) => porColisor.TryGetValue(colisor, out alvo);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar() { Cone.Clear(); porColisor.Clear(); }
    }
}
