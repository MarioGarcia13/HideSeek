using Game.HideSeek.Net;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.HideSeek.UI
{
    /// <summary>One seat in the lobby: a player's picture, name and ready light, or "waiting" while it is free.</summary>
    public sealed class LobbyPlayerSlot : MonoBehaviour
    {
        [SerializeField] private GameObject _taken;
        [SerializeField] private GameObject _free;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _tag;
        [SerializeField] private Image _light;
        [SerializeField] private TMP_Text _lightLabel;
        [SerializeField] private Color _readyColor = Color.green;
        [SerializeField] private Color _notReadyColor = Color.gray;

        /// <summary>Null shows a free seat.</summary>
        public void Show(LobbyPlayer player, bool isHost, bool isMe)
        {
            _taken.SetActive(player != null);
            _free.SetActive(player == null);
            if (player == null) return;
            _name.SetText(player.Name);
            _tag.SetText(isHost ? isMe ? "HOST  -  YOU" : "HOST" : isMe ? "YOU" : string.Empty);
            _light.color = player.Ready ? _readyColor : _notReadyColor;
            _lightLabel.SetText(player.Ready ? "READY" : "NOT READY");
        }
    }
}
