using System.Collections;
using System.Collections.Generic;
using UnityEngine;


namespace Mustaverse.DEAL
{
    public class GlobalEnum
    {
        public enum AvatarType
        {
            Player,
            OtherPlayer,
            Npc,
            OtherNpc,
        }
        
        public enum PokerSuit
        {
            Spade,
            Heart,
            Diamond,
            Club,
            Joker,
            None,
        }

        public enum XRAction
        {
            Grab,
            Release,
            TakeSeat,
            Move,
        }
        
        public enum PropertyType
        {
            Void,
            Int,
            Float,
            String,
            Bool,
            Vector2,
            Vector3,
            Vector4,
            Color,
            Object,
            ActorArgs,
            CardSO,
        }
    }
}