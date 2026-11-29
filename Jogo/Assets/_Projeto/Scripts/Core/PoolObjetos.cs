using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Reserva limitada de objetos desligados; devolução repetida é inofensiva.</summary>
    public class PoolObjetos
    {
        private readonly string nomeRaiz;
        private readonly List<VinculoPoolObjetos> livres;
        private Transform raiz;
        private VinculoPoolObjetos primeiraPendente, ultimaPendente;

        // Limites de retenção, não de criação: quem instancia fora do pool deve limitar os ativos.
        // Parâmetros permitem ao chamador fornecer os valores da sua configuração.
        public int CapacidadeMaxima { get; }
        public int CapacidadePorChave { get; }
        public int TotalLivres { get { RemoverDestruidos(); return livres.Count; } }
        public int Descartados { get; private set; }

        /// <summary>Permite ao dono remover o objeto dos seus caches antes da destruição por excesso.</summary>
        public event Action<GameObject> Descartou;

        public PoolObjetos(string nomeRaiz, int capacidadeMaxima = 256, int capacidadePorChave = 64)
        {
            this.nomeRaiz = nomeRaiz;
            CapacidadeMaxima = Mathf.Max(1, capacidadeMaxima);
            CapacidadePorChave = Mathf.Clamp(capacidadePorChave, 1, CapacidadeMaxima);
            livres = new List<VinculoPoolObjetos>(CapacidadeMaxima);
        }

        public int Livres(string chave)
        {
            RemoverDestruidos();
            int quantidade = 0;
            for (int i = 0; i < livres.Count; i++)
                if (livres[i].Chave == chave) quantidade++;
            return quantidade;
        }

        /// <summary>
        /// Liga uma instância nova ao pool ANTES do primeiro uso, para também recolher OnDisable externo.
        /// Instâncias pré-aquecidas por Devolver já ficam registradas automaticamente.
        /// </summary>
        public void Registrar(string chave, GameObject objeto)
        {
            if (objeto == null || string.IsNullOrEmpty(chave)) return;
            objeto.TryGetComponent(out VinculoPoolObjetos vinculo);
            if (vinculo != null && vinculo.Dono != null) return;
            if (raiz == null)
            {
                raiz = new GameObject(nomeRaiz).transform;
                raiz.gameObject.AddComponent<RaizPoolObjetos>().Dono = this;
            }
            if (vinculo == null)
            {
                vinculo = objeto.AddComponent<VinculoPoolObjetos>();
                Jogo.Qualidade.ParticulasPorPerfil.Cobrir(objeto); // M5-02: instância nova de efeito segue o perfil
            }
            vinculo.Dono = this;
            vinculo.Chave = chave;
        }

        public GameObject TentarPegar(string chave)
        {
            RecolherDesligados();
            RemoverDestruidos();
            for (int i = livres.Count - 1; i >= 0; i--)
            {
                VinculoPoolObjetos vinculo = livres[i];
                if (vinculo.Chave != chave) continue;
                RetirarLivre(i);
                vinculo.Guardado = false;
                GameObject objeto = vinculo.gameObject;
                objeto.transform.SetParent(null, false);
                objeto.SetActive(true);
                return objeto;
            }
            return null;
        }

        public void Devolver(string chave, GameObject objeto)
        {
            if (objeto == null || string.IsNullOrEmpty(chave)) return;
            Registrar(chave, objeto);
            objeto.TryGetComponent(out VinculoPoolObjetos vinculo);
            if (vinculo.Dono != this || vinculo.Guardado || vinculo.Descartado) return;
            // Marca ANTES do OnDisable, que pode pedir a mesma devolução outra vez.
            vinculo.Guardado = true;
            objeto.SetActive(false);
            if (raiz == null || !objeto.scene.isLoaded) return; // cena sendo encerrada
            RemoverDestruidos();
            if (livres.Count >= CapacidadeMaxima || Livres(vinculo.Chave) >= CapacidadePorChave)
            {
                vinculo.Descartado = true;
                Descartados++;
                try { Descartou?.Invoke(objeto); }
                finally { UnityEngine.Object.Destroy(objeto); }
                return;
            }
            objeto.transform.SetParent(raiz, false);
            livres.Add(vinculo);
        }

        internal void AgendarDevolucao(VinculoPoolObjetos vinculo)
        {
            if (raiz == null || vinculo.Guardado || vinculo.Descartado || vinculo.Pendente) return;
            vinculo.Pendente = true;
            if (ReferenceEquals(ultimaPendente, null)) primeiraPendente = vinculo;
            else ultimaPendente.Proximo = vinculo;
            ultimaPendente = vinculo;
        }

        internal void RecolherDesligados()
        {
            // Fora do OnDisable: Unity proíbe trocar o pai durante a desativação da hierarquia.
            while (!ReferenceEquals(primeiraPendente, null))
            {
                VinculoPoolObjetos vinculo = primeiraPendente;
                primeiraPendente = vinculo.Proximo;
                vinculo.Proximo = null;
                vinculo.Pendente = false;
                if (ReferenceEquals(primeiraPendente, null)) ultimaPendente = null;
                if (vinculo != null && !vinculo.gameObject.activeInHierarchy && raiz != null)
                    Devolver(vinculo.Chave, vinculo.gameObject);
            }
        }

        internal void EncerrarCena()
        {
            raiz = null;
            livres.Clear();
            primeiraPendente = ultimaPendente = null;
        }

        private void RemoverDestruidos()
        {
            for (int i = livres.Count - 1; i >= 0; i--)
                if (livres[i] == null) RetirarLivre(i);
        }

        private void RetirarLivre(int indice)
        {
            int ultimo = livres.Count - 1;
            livres[indice] = livres[ultimo];
            livres.RemoveAt(ultimo);
        }
    }

    // Componentes criados em execução; não são anexados a prefabs nem serializados em cenas.
    [DisallowMultipleComponent]
    public sealed class VinculoPoolObjetos : MonoBehaviour
    {
        internal PoolObjetos Dono;
        internal string Chave;
        internal bool Guardado, Descartado, Pendente;
        internal VinculoPoolObjetos Proximo;
        private void OnDisable() => Dono?.AgendarDevolucao(this);
    }

    public sealed class RaizPoolObjetos : MonoBehaviour
    {
        internal PoolObjetos Dono;
        private void LateUpdate() => Dono?.RecolherDesligados();
        private void OnDestroy() => Dono?.EncerrarCena();
    }
}
