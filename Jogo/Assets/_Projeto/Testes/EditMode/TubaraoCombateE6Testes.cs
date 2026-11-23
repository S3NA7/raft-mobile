using System.Collections.Generic;
using System.Reflection;
using Jogo.Combate;
using Jogo.Core;
using Jogo.Inimigos;
using Jogo.Mundo;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>Exercita a Vida usada pela Arma, sem abrir cena ou tocar no save.</summary>
    public sealed class TubaraoCombateE6Testes
    {
        private static readonly BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Campo(object dono, string nome, object valor) => dono.GetType().GetField(nome, Privado).SetValue(dono, valor);

        [TestCase(TipoDano.Perfuracao)]
        [TestCase(TipoDano.Corte)]
        [TestCase(TipoDano.Impacto)]
        public void VidaDoTubaraoPreservaTresGolpesETiposDeArma(TipoDano tipo)
        {
            var instancia = typeof(Partida).GetField("<Instancia>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
            var anterior = instancia.GetValue(null);
            var existentes = new HashSet<ItemFlutuante>(Object.FindObjectsByType<ItemFlutuante>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            var objetoPartida = new GameObject("Partida E6 teste"); objetoPartida.SetActive(false);
            var objetoTubarao = new GameObject("Tubarão E6 teste"); objetoTubarao.SetActive(false);
            var corpo = new GameObject("Corpo E6 teste"); corpo.SetActive(false);
            var nado = ScriptableObject.CreateInstance<ConfiguracaoNadoTubarao>();
            try
            {
                var partida = objetoPartida.AddComponent<Partida>(); Campo(partida, "usarSave", false);
                Campo(partida, "<Estado>k__BackingField", new EstadoJogo()); instancia.SetValue(null, partida);
                var tubarao = objetoTubarao.AddComponent<Tubarao>();
                Campo(tubarao, "nado", nado); Campo(tubarao, "corpo", corpo.transform);
                typeof(Tubarao).GetMethod("PrepararVida", Privado).Invoke(tubarao, null);
                var vida = objetoTubarao.GetComponent<Vida>();
                // Neutraliza ajustes de dificuldade do asset para testar só o contrato de três golpes.
                vida.Configurar(new EstadoVida(100f, 100f, Faccao.Fauna));
                int golpes = 0; TipoDano recebido = default;
                partida.Eventos.TubaraoAtingido += d => { golpes++; recebido = d.tipo; };
                var dano = new Dano(10f, tipo, Faccao.Jogador, "jogador");
                vida.ReceberDano(dano); vida.ReceberDano(dano);
                Assert.That(tubarao.EstadoAtual, Is.EqualTo("Recuando"));
                vida.ReceberDano(dano);
                Assert.That(tubarao.EstadoAtual, Is.EqualTo("Fugindo"));
                Assert.That(golpes, Is.EqualTo(3)); Assert.That(recebido, Is.EqualTo(tipo));
                vida.ReceberDano(new Dano(1000f, tipo, Faccao.Jogador, "jogador"));
                Assert.That(tubarao.EstadoAtual, Is.EqualTo("Morto"));
                Assert.That(vida.Atual, Is.Zero);
            }
            finally
            {
                foreach (var item in Object.FindObjectsByType<ItemFlutuante>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (!existentes.Contains(item)) Object.DestroyImmediate(item.gameObject);
                Object.DestroyImmediate(objetoTubarao); Object.DestroyImmediate(corpo); Object.DestroyImmediate(objetoPartida);
                Object.DestroyImmediate(nado); instancia.SetValue(null, anterior);
            }
        }
    }
}
