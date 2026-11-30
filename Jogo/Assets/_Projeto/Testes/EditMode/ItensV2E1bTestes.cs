using System.Collections.Generic;
using Jogo.Itens;
using NUnit.Framework;
using UnityEngine;
namespace Jogo.Testes
{
    public class ItensV2E1bTestes
    {
        private sealed class Usuario : IUsuarioItem
        {
            public bool Caido { get; set; }
            public bool podeEquipar;
            public float fome, sede, cura, revivido;
            public string equipada;
            public readonly HashSet<string> receitas = new HashSet<string>();
            public bool PodeEquipar(string id) => podeEquipar;
            public bool ConheceReceita(string id) => receitas.Contains(id);
            public void Nutrir(float f, float s) { fome += f; sede += s; }
            public void Curar(float valor) => cura += valor;
            public void Reviver(float fracao) { revivido = fracao; Caido = false; }
            public void AprenderReceita(string id) => receitas.Add(id);
            public void Equipar(string id) => equipada = id;
            public int extras;
            public bool PodeAmpliarMochila(int espacos) => extras + espacos <= Inventario.MaximoExtras;
            public void AmpliarMochila(int espacos) => extras += espacos;
        }
        private ItemDefinicao item;
        private Inventario inventario;
        private Usuario usuario;
        [SetUp] public void Preparar()
        {
            item = ScriptableObject.CreateInstance<ItemDefinicao>(); item.id = "teste";
            inventario = new Inventario(); inventario.Adicionar(item.id, 2); usuario = new Usuario();
        }
        [TearDown] public void Limpar()
        {
            foreach (var efeito in item.efeitos) if (efeito != null) Object.DestroyImmediate(efeito);
            Object.DestroyImmediate(item);
        }
        [Test] public void MigracaoPreservaNutricaoEReexecutarNaoDuplicaEfeito()
        {
            item.fome = 6; item.sede = 18; MigracaoItemV2.Aplicar(item);
            var efeito = item.efeitos[0]; MigracaoItemV2.Aplicar(item);
            Assert.That(item.efeitos.Length, Is.EqualTo(1)); Assert.That(item.efeitos[0], Is.SameAs(efeito));
            Assert.That(UsoItem.Usar(item, inventario, usuario), Is.True);
            Assert.That(usuario.fome, Is.EqualTo(6)); Assert.That(usuario.sede, Is.EqualTo(18));
            Assert.That(inventario.Quantidade(item.id), Is.EqualTo(1));
        }
        [Test] public void EfeitoEquiparNaoConsomeFerramenta()
        {
            item.efeitos = new EfeitoItem[] { ScriptableObject.CreateInstance<EfeitoEquipar>() };
            Assert.That(UsoItem.Usar(item, inventario, usuario), Is.False);
            usuario.podeEquipar = true; Assert.That(UsoItem.Usar(item, inventario, usuario), Is.True);
            Assert.That(usuario.equipada, Is.EqualTo(item.id)); Assert.That(inventario.Quantidade(item.id), Is.EqualTo(2));
        }
        [Test] public void CurarEAprenderValidamTudoAntesDeGastar()
        {
            var cura = ScriptableObject.CreateInstance<EfeitoCurar>(); cura.valor = 20;
            var aprender = ScriptableObject.CreateInstance<EfeitoAprenderReceita>(); aprender.receita = "receita_teste";
            item.efeitos = new EfeitoItem[] { cura, aprender };
            Assert.That(UsoItem.Usar(item, inventario, usuario), Is.True);
            Assert.That(usuario.cura, Is.EqualTo(20)); Assert.That(usuario.ConheceReceita(aprender.receita), Is.True);
            Assert.That(UsoItem.Usar(item, inventario, usuario), Is.False);
            Assert.That(usuario.cura, Is.EqualTo(20)); Assert.That(inventario.Quantidade(item.id), Is.EqualTo(1));
        }
        [Test] public void ReviverSoConsomeQuandoAlvoEstaCaido()
        {
            var efeito = ScriptableObject.CreateInstance<EfeitoReviver>(); efeito.fracaoVida = 0.4f; item.efeitos = new EfeitoItem[] { efeito };
            Assert.That(UsoItem.Usar(item, inventario, usuario), Is.False);
            usuario.Caido = true; Assert.That(UsoItem.Usar(item, inventario, usuario), Is.True);
            Assert.That(usuario.revivido, Is.EqualTo(0.4f)); Assert.That(inventario.Quantidade(item.id), Is.EqualTo(1));
        }
        [Test] public void ItemV2AutoralNaoDependeDoIdLegado()
        {
            item.versaoDados = 2; item.equipavel = true; item.acaoPrincipal = AcaoPrincipal.CorpoACorpo;
            item.categoria = CategoriaItem.Ferramenta; item.pilhaMaxima = 7;
            MigracaoItemV2.Aplicar(item);
            Assert.That(item.equipavel, Is.True); Assert.That(item.acaoPrincipal, Is.EqualTo(AcaoPrincipal.CorpoACorpo));
            Assert.That(item.pilhaMaxima, Is.EqualTo(7));
        }
    }
}
