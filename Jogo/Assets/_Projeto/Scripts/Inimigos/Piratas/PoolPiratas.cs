using System.Collections.Generic;
using Jogo.Core;
using UnityEngine;

namespace Jogo.Inimigos.Piratas
{
    /// <summary>
    /// Pool compartilhado dos objetos frequentes dos piratas (E9): balas de canhão, anéis de aviso de impacto,
    /// fumaça de disparo e bolhas de afundamento. Usa o <see cref="PoolObjetos"/> do projeto e mantém cache de
    /// componentes para evitar GetComponent em tempo de disparo.
    /// </summary>
    public static class PoolPiratas
    {
        private const string ChaveBala = "bala_pirata";
        private const string ChaveAnel = "anel_impacto";
        private const string ChaveFumaca = "fumaca_canhao";
        private const string ChaveBolha = "bolhas_navio";

        private static PoolObjetos pool;
        private static readonly Dictionary<GameObject, BalaCanhaoPirata> balas = new Dictionary<GameObject, BalaCanhaoPirata>(12);
        private static readonly Dictionary<GameObject, AnelImpactoNavio> aneis = new Dictionary<GameObject, AnelImpactoNavio>(8);
        private static readonly Dictionary<GameObject, EfeitoPoolPirata> efeitos = new Dictionary<GameObject, EfeitoPoolPirata>(16);

        private static GameObject prefabBala;
        private static GameObject prefabAnel;
        private static GameObject prefabFumaca;
        private static GameObject prefabBolha;
        private static bool buscouFumaca, buscouBolha;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            pool = null;
            balas.Clear();
            aneis.Clear();
            efeitos.Clear();
            prefabBala = null;
            prefabAnel = null;
            prefabFumaca = null;
            prefabBolha = null;
            buscouFumaca = false;
            buscouBolha = false;
        }

        private static PoolObjetos Pool
        {
            get
            {
                if (pool == null) pool = new PoolObjetos("Pool piratas");
                return pool;
            }
        }

        /// <summary>Pré-aquece alguns objetos no pool quando um navio entra em cena (evita instanciar no 1º tiro).</summary>
        public static void PreAquecer()
        {
            GarantirPool(ChaveBala, ref prefabBala, "Piratas/BalaCanhaoPirata", 4);
            GarantirPool(ChaveAnel, ref prefabAnel, "Piratas/AnelImpacto", 3);
            if (!buscouFumaca)
            {
                buscouFumaca = true;
                prefabFumaca = Resources.Load<GameObject>("Piratas/FumacaCanhao");
            }
            if (prefabFumaca != null) GarantirPoolExistente(ChaveFumaca, prefabFumaca, 4);
            if (!buscouBolha)
            {
                buscouBolha = true;
                prefabBolha = Resources.Load<GameObject>("Piratas/BolhasNavio");
            }
            if (prefabBolha != null) GarantirPoolExistente(ChaveBolha, prefabBolha, 3);
        }

        public static BalaCanhaoPirata PegarBala()
        {
            GameObject obj = Pool.TentarPegar(ChaveBala);
            if (obj == null)
            {
                if (prefabBala == null) prefabBala = Resources.Load<GameObject>("Piratas/BalaCanhaoPirata");
                if (prefabBala == null) return null;
                obj = Object.Instantiate(prefabBala);
            }
            if (!balas.TryGetValue(obj, out BalaCanhaoPirata bala) || bala == null)
            {
                bala = obj.GetComponent<BalaCanhaoPirata>();
                if (bala == null) bala = obj.AddComponent<BalaCanhaoPirata>();
                balas[obj] = bala;
            }
            return bala;
        }

        public static void DevolverBala(BalaCanhaoPirata bala)
        {
            if (bala == null) return;
            Pool.Devolver(ChaveBala, bala.gameObject);
        }

        public static AnelImpactoNavio PegarAnel()
        {
            GameObject obj = Pool.TentarPegar(ChaveAnel);
            if (obj == null)
            {
                if (prefabAnel == null) prefabAnel = Resources.Load<GameObject>("Piratas/AnelImpacto");
                if (prefabAnel == null) return null;
                obj = Object.Instantiate(prefabAnel);
            }
            if (!aneis.TryGetValue(obj, out AnelImpactoNavio anel) || anel == null)
            {
                anel = obj.GetComponent<AnelImpactoNavio>();
                if (anel == null) anel = obj.AddComponent<AnelImpactoNavio>();
                aneis[obj] = anel;
            }
            return anel;
        }

        public static void DevolverAnel(AnelImpactoNavio anel)
        {
            if (anel == null) return;
            Pool.Devolver(ChaveAnel, anel.gameObject);
        }

        public static void EmitirFumaca(Vector3 posicao)
        {
            if (!buscouFumaca)
            {
                buscouFumaca = true;
                prefabFumaca = Resources.Load<GameObject>("Piratas/FumacaCanhao");
            }
            EmitirEfeito(ChaveFumaca, prefabFumaca, posicao);
        }

        public static void EmitirBolha(Vector3 posicao)
        {
            if (!buscouBolha)
            {
                buscouBolha = true;
                prefabBolha = Resources.Load<GameObject>("Piratas/BolhasNavio");
            }
            EmitirEfeito(ChaveBolha, prefabBolha, posicao);
        }

        private static void EmitirEfeito(string chave, GameObject prefab, Vector3 posicao)
        {
            if (prefab == null) return;
            GameObject obj = Pool.TentarPegar(chave);
            if (obj == null) obj = Object.Instantiate(prefab);
            if (!efeitos.TryGetValue(obj, out EfeitoPoolPirata efeito) || efeito == null)
            {
                efeito = obj.GetComponent<EfeitoPoolPirata>();
                if (efeito == null) efeito = obj.AddComponent<EfeitoPoolPirata>();
                efeitos[obj] = efeito;
            }
            efeito.Emitir(Pool, chave, posicao);
        }

        private static void GarantirPool(string chave, ref GameObject prefab, string recurso, int minimo)
        {
            if (prefab == null) prefab = Resources.Load<GameObject>(recurso);
            if (prefab != null) GarantirPoolExistente(chave, prefab, minimo);
        }

        private static void GarantirPoolExistente(string chave, GameObject prefab, int minimo)
        {
            int faltam = minimo - Pool.Livres(chave);
            for (int i = 0; i < faltam; i++)
            {
                GameObject obj = Object.Instantiate(prefab);
                if (chave == ChaveBala) balas[obj] = obj.GetComponent<BalaCanhaoPirata>();
                else if (chave == ChaveAnel) aneis[obj] = obj.GetComponent<AnelImpactoNavio>();
                else efeitos[obj] = obj.GetComponent<EfeitoPoolPirata>();
                Pool.Devolver(chave, obj);
            }
        }
    }
}
