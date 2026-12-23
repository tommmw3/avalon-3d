#nullable disable
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Avalon.Game
{
    /// A parchment note that explains the card or token in your hand (or one you point at that lies face up).
    public partial class GameUI
    {
        GameObject _cardInfo; Text _ciTitle, _ciBody; string _ciKey;

        static readonly Dictionary<string, (string title, string text)> CardTexts = new() {
            ["merlin"] = ("Merlin (good)", "Knows who the evil players are, except Mordred. Guide your side without being obvious: if the assassin names you at the end, evil wins."),
            ["percival"] = ("Percival (good)", "Sees Merlin and Morgana, but not which is which. Protect the real Merlin."),
            ["loyal"] = ("Loyal servant of Arthur (good)", "Knows nothing at the start. Watch the votes, pick honest teams and always play success."),
            ["lancelot_good"] = ("Lancelot (good)", "A good knight who may switch sides when a loyalty card says so."),
            ["lancelot_evil"] = ("Lancelot (evil)", "An evil knight who may switch sides when a loyalty card says so."),
            ["assassin"] = ("Assassin (evil)", "Knows the other evil players. If good wins three missions, you name one player as Merlin: guess right and evil wins."),
            ["morgana"] = ("Morgana (evil)", "Looks like Merlin to Percival. Use it to confuse him."),
            ["mordred"] = ("Mordred (evil)", "Hidden from Merlin. Merlin does not know you are evil."),
            ["oberon"] = ("Oberon (evil)", "Evil, but alone: you do not know the other evil players and they do not know you."),
            ["minion"] = ("Minion of Mordred (evil)", "Knows the other evil players (except Oberon). Get onto teams and fail missions."),
            ["quest_success"] = ("Mission card: success", "Played face down on a mission. Good players must always play this."),
            ["quest_fail"] = ("Mission card: fail", "One fail makes the mission fail (on mission 4 with 7 or more players it takes two). Only evil may play it."),
            ["token_approve"] = ("Vote: approve", "Reveal it to accept the proposed team. A majority of approves sends the team."),
            ["token_reject"] = ("Vote: reject", "Reveal it to turn the team down. The next player becomes leader."),
            ["token_team"] = ("Team token", "The leader hands one to each player chosen for the mission."),
            ["token_leader"] = ("Leader crown", "The leader picks the team for this round, then everyone votes."),
            ["token_vote"] = ("Vote track marker", "Moves up each time a team is rejected. Five rejections in a row and evil wins."),
            ["token_round"] = ("Round marker", "Shows which mission is being played."),
            ["token_lady"] = ("Lady of the Lake", "Its holder secretly looks at another player's loyalty, then passes it to them."),
            ["token_score_good"] = ("Score: good", "Marks a mission won by good. Three wins the game, unless the assassin finds Merlin."),
            ["token_score_evil"] = ("Score: evil", "Marks a mission won by evil. Three and evil wins."),
            ["loyalty_switch"] = ("Loyalty card: switch", "Both Lancelots change sides."),
            ["loyalty_nochange"] = ("Loyalty card: no change", "Nothing happens to the Lancelots this time."),
            ["board"] = ("Mission board", "Shows how many players go on each mission for this player count."),
            ["rules"] = ("Rules sheet", "The full rules of the game."),
        };

        void BuildCardInfo() {
            _cardInfo = Panel(transform, "CardInfo", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, -120), new Vector2(430, 230), new Color(0.05f, 0.05f, 0.07f, 0.95f));
            ((RectTransform)_cardInfo.transform).pivot = new Vector2(0, 0.5f);
            var col = Column(_cardInfo.transform, 6, 34);
            _ciTitle = Label(col, "", 25, Gold, TextAnchor.MiddleLeft, 36, 360);
            _ciBody = Label(col, "", 19, Color.white, TextAnchor.UpperLeft, 130, 360);
            _ciBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _cardInfo.SetActive(false);
        }

        static string CardKey(CardBehaviour c) {
            var mr = c != null ? c.GetComponentInChildren<MeshRenderer>() : null;
            if (mr == null || mr.sharedMaterials.Length == 0 || mr.sharedMaterials[0] == null) return null;
            string k = mr.sharedMaterials[0].name.Replace(" (Instance)", "").Replace(".png", "").Replace("char_", "");
            if (k.StartsWith("back_")) return null;
            if (k.StartsWith("loyal") && !k.StartsWith("loyalty")) return "loyal";
            if (k.StartsWith("minion")) return "minion";
            if (k.StartsWith("board")) return "board";
            return CardTexts.ContainsKey(k) ? k : null;
        }

        void RefreshCardInfo(FirstPersonHands hands) {
            var c = hands.HeldCard;
            if (c == null && hands.HoverCard != null && hands.HoverCard.transform.up.y > 0.5f) c = hands.HoverCard;   // face up on the table
            var key = CardKey(c);
            if (key == _ciKey) return;
            _ciKey = key;
            _cardInfo.SetActive(key != null);
            if (key == null) return;
            _ciTitle.text = CardTexts[key].title; _ciBody.text = CardTexts[key].text;
        }
    }
}
