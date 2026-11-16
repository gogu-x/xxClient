using UnityEngine;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private readonly Sprite[] _battleScenes = new Sprite[2];
        private static int _lastScene = -1;
        private int _selectedScene;

        private void SelectBattleEnvironment(bool randomize)
        {
            string[] names = { "BattleScenes/CloudArena", "BattleScenes/MoonArena" };
            for (int i = 0; i < names.Length; i++)
            {
                if (_battleScenes[i] != null) continue;
                var texture = Resources.Load<Texture2D>(names[i]);
                if (texture != null)
                    _battleScenes[i] = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                        new Vector2(.5f, .5f), 100f);
            }
            if (randomize)
            {
                _selectedScene = _lastScene < 0 ? Random.Range(0, _battleScenes.Length) : 1 - _lastScene;
                _lastScene = _selectedScene;
            }
            var selected = _battleScenes[_selectedScene] != null ? _battleScenes[_selectedScene] : _battleScenes[1 - _selectedScene];
            _landscapeBackgroundSprite = selected;
            _portraitBackgroundSprite = selected;
            RefreshEnvironmentLabel();
            UpdateBackgroundSprite();
            FitBattleBackground();
        }

        private void RefreshEnvironmentLabel()
        {
            if (_environmentLabel != null) _environmentLabel.text = _selectedScene == 0 ? "云海仙台" : "月下竹庭";
        }

        private void ReleaseBattleEnvironments()
        {
            if (_battleBackground != null) _battleBackground.sprite = null;
            _landscapeBackgroundSprite = null;
            _portraitBackgroundSprite = null;
            for (int i = 0; i < _battleScenes.Length; i++)
            {
                if (_battleScenes[i] != null) Destroy(_battleScenes[i]);
                _battleScenes[i] = null;
            }
        }
    }
}
