using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.HideSeek.UI
{
    /// <summary>Fills a row with one card per map, copied from a template card. Used by the solo menu and the lobby.</summary>
    internal static class MapCards
    {
        public static void Build(MapCatalog catalog, Button template, Transform row, Action<string> pick)
        {
            template.gameObject.SetActive(false);
            foreach (var map in catalog.Maps)
            {
                var card = UnityEngine.Object.Instantiate(template, row);
                card.gameObject.SetActive(true);
                card.name = "Card_" + map.Scene;
                foreach (var text in card.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (text.name == "Name") text.SetText(map.DisplayName);
                    else if (text.name == "Description") text.SetText(map.Description);
                }
                var preview = card.transform.Find("Preview");
                if (preview != null && map.Preview != null) preview.GetComponent<Image>().sprite = map.Preview;
                var accent = card.transform.Find("Accent");
                if (accent != null) accent.GetComponent<Image>().color = map.Accent;
                card.interactable = Application.CanStreamedLevelBeLoaded(map.Scene);
                string scene = map.Scene;
                card.onClick.AddListener(() => pick(scene));
            }
        }
    }
}
