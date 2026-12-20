namespace HouseParty
{
    // Independent of the party clock. An advance is an input edge, never a held key.
    internal sealed class TrueEndingSequence
    {
        internal enum Phase { Discovery, Fade, Dialogue, Interlude, Silence, Blackout, Return }
        internal Phase Stage { get; private set; }
        internal float Elapsed { get; private set; }
        internal int Index { get; private set; }
        internal bool IsDylan => Index % 2 == 0;
        internal string Text => Lines[Index];
        // The first exchange takes place at the door, entirely in the dark.
        const int FirstBedroomLine = 2;
        internal bool ShowBedroom => Index >= FirstBedroomLine && (Stage == Phase.Dialogue || Stage == Phase.Silence);
        internal bool SceneStart => Stage == Phase.Dialogue && (Index == 0 || Index == FirstBedroomLine);
        internal const float InterludeTime = 2.5f, StairsAt = .55f;
        internal const float FadeTime = .46f, SilenceTime = 1.8f, BlackTime = 2f;

        static readonly string[] Lines =
        {
            "샘, 일찍 왔네? 파티는 9시부터인데.",
            "마침 직전 파티가 일찍 끝나서 미리 왔지.",
            "근데 샘, 슬슬 내 돈 갚을 때도 되지 않았어?",
            "딜런, 친구끼리 그렇게 독촉해야겠어?",
            "그거 우리 부모님 사망보험금인 거 알잖아.",
            "알지, 나중에 두배로 줄 테니까 기다리라고 했잖아!",
            "그치만 이젠 나도 여유가 없어. 이제 제이미랑 결혼 준비도 해야 하고.\n최대한 빨리 갚아줄 수 있을까?",
            "...쫑알쫑알 시끄럽네. 부모님이 없어서 그런가.",
            "...뭐?",
            "이미 그 돈 카지노에서 다 날렸어. 이제 없다고.",
            "...진심이야?",
            "처음부터 고아였다고 생각하고 없는 돈인 셈 쳐.\n나중에 내가 성공하면 돌려줄테니까.",
            "....."
        };

        internal TrueEndingSequence(bool replay)
        {
            Stage = replay ? Phase.Fade : Phase.Discovery;
        }

        void Enter(Phase next)
        {
            Stage = next;
            Elapsed = 0;
        }

        internal void Tick(float dt, bool advance)
        {
            Elapsed += dt;
            switch (Stage)
            {
                case Phase.Discovery:
                    // Keep the fourth finder's line visible, even if the player is downstairs.
                    if (Elapsed >= 4.2f || (advance && Elapsed >= .45f)) Enter(Phase.Fade);
                    break;
                case Phase.Fade:
                    if (Elapsed >= FadeTime) Enter(Phase.Dialogue);
                    break;
                case Phase.Dialogue:
                    if (!advance || (SceneStart && Elapsed < .20f)) break;
                    if (Index + 1 == FirstBedroomLine)
                    {
                        Enter(Phase.Interlude);
                        break;
                    }
                    Index++;
                    Enter(Index == Lines.Length - 1 ? Phase.Silence : Phase.Dialogue);
                    break;
                case Phase.Interlude:
                    if (Elapsed >= InterludeTime)
                    {
                        Index = FirstBedroomLine;
                        Enter(Phase.Dialogue);
                    }
                    break;
                case Phase.Silence:
                    if (Elapsed >= SilenceTime) Enter(Phase.Blackout);
                    break;
                case Phase.Blackout:
                    if (Elapsed >= BlackTime) Enter(Phase.Return);
                    break;
            }
        }
    }
}
