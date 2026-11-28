using System.Collections.Generic;
using System.Text;
using Jogo.Ferramentas;
using Jogo.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.U2D;

namespace Jogo.Testes
{
    /// <summary>
    /// M0-03: todo caractere usado nos textos do jogo existe nas fontes Fredoka (sem "□"), e todo ícone da
    /// pasta UI/Icones está dentro do AtlasUI (sem chamadas de desenho extras na HUD).
    /// </summary>
    public class FonteAtlasTestes
    {
        [Test]
        public void TodoCaractereDosTextosExisteNasFontes()
        {
            var tema = AssetDatabase.LoadAssetAtPath<TemaUI>(MontarTemaUI.CaminhoTema);
            Assert.IsNotNull(tema, "falta o TemaUI");
            string necessarios = MontarTemaUI.CaracteresNecessarios();
            Assert.Greater(necessarios.Length, 60);
            foreach (TMP_FontAsset fonte in new[] { tema.fonteBold, tema.fonteSemiBold })
            {
                Assert.IsNotNull(fonte, "fonte faltando no TemaUI");
                var faltando = new StringBuilder();
                foreach (char c in necessarios)
                {
                    if (char.IsWhiteSpace(c)) continue;
                    if (!fonte.HasCharacter(c, false, false)) faltando.Append(c);
                }
                Assert.AreEqual("", faltando.ToString(), $"{fonte.name} não tem estes caracteres");
            }
        }

        [Test]
        public void TodoIconeEstaNoAtlasUI()
        {
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(MontarAtlasUI.CaminhoAtlas);
            Assert.IsNotNull(atlas, "falta o AtlasUI");
            var nomes = new HashSet<string>();
            var clones = new Sprite[atlas.spriteCount];
            int lidos = atlas.GetSprites(clones);
            for (int i = 0; i < lidos; i++)
            {
                if (clones[i] == null) continue;
                nomes.Add(clones[i].name.Replace("(Clone)", ""));
                Object.DestroyImmediate(clones[i]);
            }
            var fora = new List<string>();
            foreach (string icone in MontarAtlasUI.IconesEsperados())
            {
                Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(icone);
                string nome = s != null ? s.name : System.IO.Path.GetFileNameWithoutExtension(icone);
                if (!nomes.Contains(nome)) fora.Add(icone);
            }
            Assert.IsEmpty(fora, "ícones fora do AtlasUI: " + string.Join(", ", fora));
        }
    }
}
