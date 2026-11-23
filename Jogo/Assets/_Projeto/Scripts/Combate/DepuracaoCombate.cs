#if UNITY_EDITOR || JOGO_TESTE
using Jogo.Core;
using Jogo.Jogador;
using Jogo.Qualidade;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Jogo.Combate
{
    /// <summary>Acrescenta ações ao painel existente sem alterar o módulo de depuração.</summary>
    public sealed class DepuracaoCombate : MonoBehaviour
    {
        private readonly GameObject[] botoes = new GameObject[4];
        private GameObject alvo;
        private Arma arma;
        private void Start()
        {
            arma = GetComponent<Arma>();
            var menu = FindAnyObjectByType<MenuDepuracao>();
            if (menu == null) return;
            var painel = menu.transform.Find("Painel");
            var modelo = painel != null ? painel.GetComponentInChildren<Button>(true) : null;
            if (modelo == null) return;
            Adicionar(modelo, painel, 0, "Dar kit de combate E6", DarKit);
            Adicionar(modelo, painel, 1, "Fabricar canhão E6", FabricarCanhao);
            Adicionar(modelo, painel, 2, "Alvo a 40 m E6", CriarAlvo);
            Adicionar(modelo, painel, 3, "Mira E6: ligar/desligar", AlternarMira);
        }
        private void Adicionar(Button modelo, Transform painel, int indice, string rotulo, UnityAction acao)
        {
            var copia = Instantiate(modelo, painel);
            botoes[indice] = copia.gameObject;
            copia.name = rotulo;
            ((RectTransform)copia.transform).anchoredPosition = new Vector2(-205f + indice % 2 * 410f, -310f - indice / 2 * 80f);
            copia.onClick = new Button.ButtonClickedEvent(); copia.onClick.AddListener(acao);
            copia.GetComponentInChildren<Text>().text = rotulo;
        }
        private void DarKit()
        {
            var p = Partida.Instancia;
            if (p == null) return;
            p.Dar("lanca", 1); p.Dar("espada_sucata", 1); p.Dar("arco", 1); p.Dar("besta", 1);
            p.Dar("flecha", 60); p.Dar("virote", 60); p.Dar("bala_canhao", 30);
            p.Dar("tabua", 20); p.Dar("corda", 10); p.Dar("peca_motor", 20);
        }
        private void FabricarCanhao()
        {
            var config = ConfiguracaoCombate.Atual;
            if (config != null && config.receitaCanhaoTeste != null) Partida.Instancia?.Fabricar(config.receitaCanhaoTeste);
        }
        private void AlternarMira() { if (arma != null) arma.forcaAssistencia = arma.forcaAssistencia > 0f ? 0f : 1f; }
        private void CriarAlvo()
        {
            var p = Partida.Instancia;
            var config = ConfiguracaoCombate.Atual;
            if (p == null || p.Jogador == null || config == null || config.prefabAlvoTeste == null) return;
            var canhao = arma.Canhao != null ? arma.Canhao : FindAnyObjectByType<CanhaoJangada>();
            Transform referencia = canhao != null ? canhao.Cano : p.Jogador.Cabeca;
            Vector3 frente = Vector3.ProjectOnPlane(referencia.forward, Vector3.up).normalized;
            if (frente.sqrMagnitude < 0.1f) frente = Vector3.forward;
            if (alvo != null) Destroy(alvo);
            alvo = Instantiate(config.prefabAlvoTeste, referencia.position + frente * config.distanciaAlvoTeste, Quaternion.LookRotation(-frente));
            Debug.Log("[E6] Alvo a 40 m horizontais, na altura do cano. Recriar recupera a vida. Com velocidade 30 m/s e gravidade 9,81, elevar cerca de 13 graus.");
        }
        private void OnDestroy()
        {
            foreach (var botao in botoes) if (botao != null) Destroy(botao);
            if (alvo != null) Destroy(alvo);
        }
    }
}
#endif
