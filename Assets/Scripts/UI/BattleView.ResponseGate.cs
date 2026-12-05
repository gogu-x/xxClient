using System;
using System.Collections.Generic;
using XiuXian.Network;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private global::BattleControl _control;
        private global::BattleInputReq _pendingInput;
        private ulong _eventCursor, _inputSequence;
        private double _readyAt, _retryAt;
        private ulong _readySequence;
        private long _readyServerMs = -1;
        private double _readySampleAt;
        private bool _automatic, _fallback;
        private string _rotationStart, _lastCastSkill, _target, _claim;
        private long _ownActions;
        private readonly Dictionary<string, long> _skillReadyOnAction = new();
        private readonly HashSet<string> _rejectedSkills = new();
        private UnityEngine.RectTransform _inputPanel;
        private UnityEngine.RectTransform _battleChoices, _skillList, _choiceList;
        private UnityEngine.UI.Button _modeButton;
        private global::BattleControl _commandLayout;
        private readonly List<UnityEngine.UI.Button> _attackButtons = new();
        private readonly List<UnityEngine.UI.Button> _grantButtons = new();
        private readonly Dictionary<string, UnityEngine.UI.Button> _targetButtons = new();

        private void RegisterInputHandlers(XiuXian.Network.NetworkManager net)
        {
            net.RegisterProtoHandler("BattleInputAck", global::BattleInputAck.Parser, OnInputAck);
            net.RegisterProtoHandler("ClaimBattleGrantAck", global::ClaimBattleGrantAck.Parser, OnClaimAck);
            net.RegisterProtoHandler("BattleAdmissionFailedNtf", global::BattleAdmissionFailedNtf.Parser, OnAdmissionFailed);
        }

        private void UnregisterInputHandlers(XiuXian.Network.NetworkManager net)
        {
            net.UnregisterHandler("BattleInputAck");
            net.UnregisterHandler("ClaimBattleGrantAck");
            net.UnregisterHandler("BattleAdmissionFailedNtf");
        }

        private void OnAdmissionFailed(global::BattleAdmissionFailedNtf msg)
        {
            if (BufferUntilStartAck(() => OnAdmissionFailed(msg))) return;
            if (_control == null && (_battleId == "" || _battleId == msg.BattleId))
                FailBattleResponse(LoadoutErrors.ToUserMessage((int)msg.Code), "入场失败");
        }

        private void ResetBattleInput()
        {
            _control = null;
            _pendingInput = null;
            _inputSequence = _eventCursor = 0;
            _readySequence = 0;
            _readyServerMs = -1;
            _readyAt = 0;
            _automatic = true;
            _fallback = false;
            _showCombatLog = false;
            ResetSkillRotation();
            _target = _claim = null;
            ClearInputButtons();
        }

        private void RestoreInputSnapshot(global::BattleCreatedNtf msg)
        {
            _control = msg.Controls.Count == 0 ? null : msg.Controls[0];
            _localDamageUnitId = _control?.UnitId;
            if (_control == null) return;
            _skillReadyOnAction.Clear();
            foreach (var wait in _control.SkillWaitActions)
                _skillReadyOnAction[wait.Key] = _ownActions + 1 + wait.Value;
            _inputSequence = Math.Max(_inputSequence, _control.LastInputSequence);
            if (_pendingInput?.Sequence <= _control.LastInputSequence) _pendingInput = null;
            SetInputDeadline(_control.LastInputSequence, msg.CurrentMs, _control.NextReadyMs);
            _events.RemoveAll(e => e.Sequence <= msg.SnapshotSequence);
        }

        private void ResetSkillRotation()
        {
            _ownActions = 0;
            _lastCastSkill = _rotationStart = null;
            _skillReadyOnAction.Clear();
            _rejectedSkills.Clear();
        }

        private void ObserveSkillRotation(global::BattleEvent e)
        {
            if (_control == null || e.ActorId != _control.UnitId) return;
            if (e.Type == global::BattleEventType.ActionStarted)
            {
                _ownActions++;
                _rejectedSkills.Clear();
            }
            else if (e.Type == global::BattleEventType.SkillUsed && !e.BasicAttack)
            {
                _lastCastSkill = e.SkillId;
                _skillReadyOnAction[e.SkillId] = _ownActions + BattleStatusPresentationCatalog.GetSkillCooldown(e.SkillId);
            }
            else return;
            RefreshCommandSelection();
        }

        private string NextAutomaticSkill()
        {
            if (HasSilence(_control.UnitId)) return _control.BasicSkill;
            var skills = _control.ActiveSkills;
            int start = skills.IndexOf(_rotationStart ?? "");
            if (start < 0) start = skills.IndexOf(_lastCastSkill ?? "") + 1;
            string selected = _control.BasicSkill;
            int best = int.MinValue;
            for (int offset = 0; offset < skills.Count; offset++)
            {
                string skill = skills[(start + offset) % skills.Count];
                if (skill != _control.BasicSkill && !_rejectedSkills.Contains(skill) &&
                    (!_skillReadyOnAction.TryGetValue(skill, out var ready) || _ownActions + 1 >= ready))
                {
                    if (skill == _rotationStart) return skill;
                    int priority = int.TryParse(skill, out int id) ? XiuXian.Config.GameConfig.BattleSkillCfg.Find(id)?.AutoPriority ?? 0 : 0;
                    if (selected == _control.BasicSkill || priority > best)
                    {
                        selected = skill;
                        best = priority;
                    }
                }
            }
            return selected;
        }

        private void RestoreSnapshotStatuses(global::BattleCreatedNtf msg)
        {
            ClearStatusMarkers();
            _activeStuns.Clear();
            foreach (var unit in _unitVisuals.Values) SetUnitStunned(unit, false);
            foreach (var status in msg.Statuses)
            {
                var visual = EnsureUnitVisual(status.UnitId);
                var e = new global::BattleEvent { TargetId = status.UnitId, StatusId = status.StatusId,
                    ElapsedMs = msg.CurrentMs, StatusExpireMs = status.ExpireMs,
                    StatusInstanceId = status.InstanceId, StatusVersion = status.Version };
                if (StatusKind(e) == global::StatusType.Stun)
                {
                    e.StatusType = global::StatusType.Stun;
                    ApplyStunStatus(e, visual);
                }
                ApplyStatusMarker(e, visual);
            }
        }

        private void ApplyUnitSnapshot(global::BattleUnitResult unit)
        {
            if (unit == null || string.IsNullOrEmpty(unit.InstanceId)) return;
            var visual = EnsureUnitVisual(unit.InstanceId, unit.Team == global::BattleTeam.Defender);
            _unitHp[unit.InstanceId] = Math.Max(0, unit.Hp);
            _unitMaxHp[unit.InstanceId] = Math.Max(0, unit.MaxHp);
            UpdateHealthBar(visual);
            ApplyUnitLifeVisual(visual);
        }

        private void ApplyControlUpdate(global::BattleEvent e)
        {
            if (_control == null || e.UpdatedControl?.UnitId != _control.UnitId) return;
            // 增益事件的控制信息是公开属性，可领取列表只随私人快照下发。
            var offers = _control.AvailableGrants;
            _control = e.UpdatedControl.Clone();
            _control.AvailableGrants.Clear();
            foreach (var grant in offers)
                if (grant.GrantId != e.Grant?.GrantId) _control.AvailableGrants.Add(grant);
            SetInputDeadline(_control.LastInputSequence, e.ElapsedMs, _control.NextReadyMs);
            RebuildInputButtons();
        }

        private void SetInputDeadline(ulong sequence, long currentMs, long readyMs, bool fromAck = false)
        {
            if (sequence < _readySequence || (sequence == _readySequence && currentMs < _readyServerMs)) return;
            if (sequence != _readySequence || currentMs != _readyServerMs)
            {
                _readySequence = sequence;
                _readyServerMs = currentMs;
                _readySampleAt = UnityEngine.Time.realtimeSinceStartupAsDouble;
            }
            else if (fromAck)
            {
                // A control update from this same server tick already includes the accepted input and any buff.
                return;
            }
            _readyAt = _readySampleAt + Math.Max(0, readyMs - currentMs) * .001;
        }

        private void OnInputAck(global::BattleInputAck ack)
        {
            if (_pendingInput == null || _control == null || ack.BattleId != _battleId || ack.UnitId != _control.UnitId ||
                ack.Sequence != _pendingInput.Sequence) return;
            string skill = _pendingInput.SkillId;
            _pendingInput = null;
            _fallback = (int)ack.Code != 0;
            // 过早到达的请求仍可在出手时间重试；已到时间却被拒绝的技能本轮跳过。
            if (_fallback && ack.CurrentMs >= ack.ReadyMs && skill != _control.BasicSkill)
                _rejectedSkills.Add(skill);
            SetInputDeadline(ack.Sequence, ack.CurrentMs, ack.ReadyMs, true);
            if (_fallback) _readyAt = Math.Max(_readyAt, UnityEngine.Time.realtimeSinceStartupAsDouble + .1);
            if (_fallback && !_automatic) AppendReferenceLog("本次出招未被接受，可尝试普攻或其他技能");
            RefreshCommandSelection();
        }

        private void OnClaimAck(global::ClaimBattleGrantAck ack)
        {
            if (_control == null || ack.BattleId != _battleId || ack.UnitId != _control.UnitId || ack.GrantId != _claim) return;
            _claim = null;
            if ((int)ack.Code == 0)
            {
                for (int i = _control.AvailableGrants.Count - 1; i >= 0; i--)
                    if (_control.AvailableGrants[i].GrantId == ack.GrantId) _control.AvailableGrants.RemoveAt(i);
            }
            AppendReferenceLog((int)ack.Code == 0 ? "已领取战斗增益" : LoadoutErrors.ToUserMessage((int)ack.Code));
            RebuildInputButtons();
        }

        private void UpdateBattleInput()
        {
            if (_control == null || !_registered || !_hasBattleSession || _timelinePlanner.IsSealed) return;
            if (_targetButtons.Count != _defenders.Count) RebuildInputButtons();
            else if (SelectLivingTarget()) RefreshCommandSelection();
            double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
            UpdateCommandState(now);
            if (_pendingInput != null && now >= _retryAt)
            {
                _retryAt = now + 15;
                _battleConnection.SendProto(_pendingInput);
            }
            else if (_automatic && _pendingInput == null && now >= _readyAt)
                SendAttack(NextAutomaticSkill());
        }

        private void OnBattlefieldTap()
        {
            if (_automatic || _control == null || !_registered || !_hasBattleSession || _isBattleMinimized ||
                _battleIsFinished || _timelinePlanner.IsSealed || _battleConnection == null || !_battleConnection.IsConnected ||
                UnityEngine.Time.realtimeSinceStartupAsDouble < _readyAt) return;
            SendAttack(_control.BasicSkill);
        }

        private void SendAttack(string skill)
        {
            if (_control == null || _pendingInput != null || !_unitHp.TryGetValue(_control.UnitId, out long hp) || hp <= 0) return;
            if (UnityEngine.Time.realtimeSinceStartupAsDouble < _readyAt)
            {
                AppendReferenceLog("尚未到下一次出手时间");
                return;
            }
            _pendingInput = new global::BattleInputReq { BattleId = _battleId, UnitId = _control.UnitId,
                Sequence = ++_inputSequence, SkillId = skill, TargetId = ResolveInputTarget(skill) };
            _rotationStart = null;
            _retryAt = UnityEngine.Time.realtimeSinceStartupAsDouble + 15;
            _battleConnection.SendProto(_pendingInput);
        }

        private string ResolveInputTarget(string skill)
        {
            if (_control == null || (_fallback && skill == _control.BasicSkill) || _target == null || !_unitHp.TryGetValue(_target, out var hp) || hp <= 0)
                return "";
            var rule = (global::TargetRule)BattleStatusPresentationCatalog.GetSkillTargetRule(skill);
            bool singleEnemy = rule == global::TargetRule.EnemySingle ||
                (rule == global::TargetRule.Unspecified && skill == _control.BasicSkill);
            return singleEnemy ? _target : "";
        }

        private void SelectTarget(string id)
        {
            if (_control == null || !_unitVisuals.TryGetValue(id, out var unit) || !unit.IsDefender ||
                !_unitHp.TryGetValue(id, out var hp) || hp <= 0) return;
            _target = id;
            _fallback = false;
            RefreshCommandSelection();
            RevealSelectedTarget();
        }

        private bool SelectLivingTarget()
        {
            if (_target != null && _unitHp.TryGetValue(_target, out var hp) && hp > 0) return false;
            string next = null;
            foreach (var unit in _defenders)
            {
                if (!_unitHp.TryGetValue(unit.UnitId, out hp) || hp <= 0) continue;
                next = unit.UnitId;
                break;
            }
            if (next == _target) return false;
            _target = next;
            return true;
        }

        private void UpdateCommandState(double now)
        {
            bool alive = _control != null && !IsUnitDefeated(_control.UnitId);
            bool available = alive && _pendingInput == null && now >= _readyAt;
            bool silenced = alive && HasSilence(_control.UnitId);
            float interval = Math.Max(1L, _control.ActionIntervalMs) * .001f;
            float shared = _pendingInput != null ? 1f : UnityEngine.Mathf.Clamp01((float)Math.Max(0, _readyAt - now) / interval);
            for (int i = 0; i < _attackButtons.Count; i++)
            {
                var action = _roundActions[i];
                long wait = _skillReadyOnAction.TryGetValue(action.skill, out long ready) ? Math.Max(0, ready - _ownActions - 1) : 0;
                bool rejected = _rejectedSkills.Contains(action.skill);
                bool sealedSkill = silenced && action.skill != _control.BasicSkill;
                _attackButtons[i].interactable = !sealedSkill && wait == 0 && !rejected && (_automatic ? alive && i != 0 : available);
                float skillFill = wait / (float)Math.Max(1, BattleStatusPresentationCatalog.GetSkillCooldown(action.skill) - 1);
                action.shade.fillAmount = sealedSkill || !alive || rejected ? 0f : UnityEngine.Mathf.Max(shared, skillFill);
                if (action.disabled != null)
                {
                    var button = _attackButtons[i];
                    var state = button.spriteState;
                    var disabled = action.shade.fillAmount > 0f ? button.image.sprite : action.disabled;
                    if (state.disabledSprite != disabled)
                    {
                        state.disabledSprite = disabled;
                        button.spriteState = state;
                    }
                }
                if (action.seal != null && action.seal.activeSelf != sealedSkill) action.seal.SetActive(sealedSkill);
                if (!sealedSkill && wait > 0) action.counter.SetText("{0}动", (float)wait);
                else if (action.counter.text.Length != 0) action.counter.text = "";
            }
            foreach (var entry in _targetButtons)
                entry.Value.interactable = !IsUnitDefeated(entry.Key);
            RefreshActionDetail(now, alive);
        }

        private void ClearInputButtons()
        {
            // 热重载可能只保留场景节点。旧版控件挂在设计根，新版挂在安全区框架。
            void Clear(UnityEngine.Transform parent)
            {
                if (parent == null) return;
                foreach (UnityEngine.Transform child in parent)
                {
                    if (child.name != "BattleInputs" || !child.gameObject.activeSelf) continue;
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
            }
            Clear(_referenceDesign);
            Clear(_hudFrame);
            _inputPanel = null;
            if (_logPlate != null) _logPlate.gameObject.SetActive(true);
            _battleChoices = _skillList = _choiceList = null;
            _modeButton = null;
            _basicActionDetail = null;
            _choiceScroll = null;
            _grantDetails.Clear();
            _grantLabels.Clear();
            _commandLayout = null;
            _attackButtons.Clear();
            _roundActions.Clear();
            _grantButtons.Clear();
            _targetButtons.Clear();
        }

        private void RebuildInputButtons()
        {
            if (_control != null && _commandLayout != null && _inputPanel != null &&
                _inputPanel.sizeDelta == _hudFrame.rect.size && _control.BasicSkill == _commandLayout.BasicSkill &&
                _control.ActiveSkills.Equals(_commandLayout.ActiveSkills) && _control.CarriedItems.Equals(_commandLayout.CarriedItems) && _control.AvailableGrants.Equals(_commandLayout.AvailableGrants) &&
                _targetButtons.Count == _defenders.Count && _defenders.TrueForAll(unit => _targetButtons.ContainsKey(unit.UnitId)))
            {
                SelectLivingTarget();
                RefreshCommandSelection();
                return;
            }
            float skillOffset = _skillList != null ? _skillList.anchoredPosition.y : 0f;
            float choiceOffset = _choiceList != null ? -_choiceList.anchoredPosition.x : 0f;
            ClearInputButtons();
            if (_control == null || _hudFrame == null || _logPlate == null) return;
            SelectLivingTarget();
            const float gap = 10f, choiceHeight = 94f;
            float width = _hudFrame.rect.width, height = _hudFrame.rect.height;
            _inputPanel = QuietInkUI.Rect(_hudFrame, "BattleInputs", 0, 0, width, height);

            BuildRoundCommands(width, height, skillOffset);

            const float choicesLeft = 180f;
            float choiceWidth = Math.Min(width - choicesLeft - gap, 665f);
            _battleChoices = QuietInkUI.Rect(_inputPanel, "BattleChoices", choicesLeft, height + 27,
                choiceWidth, choiceHeight);
            const float modeWidth = choiceHeight;
            _modeButton = ReferenceControl(_battleChoices, "AutoMode", "", 0, 0,
                modeWidth, choiceHeight, () => { _automatic = !_automatic; _fallback = false; RefreshCommandSelection(); }, 26);

            StyleTool(_modeButton, "Repeat", modeWidth);
            float choicesX = modeWidth + gap;
            float viewWidth = choiceWidth - choicesX;
            const float targetWidth = choiceHeight, grantWidth = choiceHeight;
            float contentWidth = _defenders.Count * (targetWidth + gap) + _control.AvailableGrants.Count * (grantWidth + gap) + targetWidth;
            if (contentWidth > 0f)
            {
                var viewport = CreateChoiceViewport(choicesX, viewWidth, contentWidth, choiceHeight);
                _choiceList = QuietInkUI.Rect(viewport, "Content", 0, 0, contentWidth, choiceHeight);
                if (contentWidth > viewWidth)
                {
                    MakeScrollable(viewport, _choiceList, false, choiceOffset);
                    ConnectChoiceScroll(viewport);
                }
            }
            float chipX = 0f;
            foreach (var unit in _defenders)
            {
                var id = unit.UnitId;
                var button = ReferenceControl(_choiceList, "Target-" + id, "",
                    chipX, 0, targetWidth, choiceHeight, () => SelectTarget(id), 25);
                StyleTool(button, "CloudGate/Health/Target", targetWidth);
                Caption(button.transform, "Selected", "•", targetWidth - 28, -2, 25, 26, 25).color = AllyJade;
                _targetButtons[id] = button;
                chipX += targetWidth + gap;
            }
            foreach (var grant in _control.AvailableGrants)
            {
                string reward = grant.EquipConfigId != 0 ? "装备增益" :
                    grant.TalentNodeId != 0 ? "天赋增益" : "状态增益";
                var button = ReferenceControl(_choiceList, "Grant-" + grant.GrantId, reward, chipX, 0,
                    grantWidth, choiceHeight, () =>
                    {
                        if (_claim != null) return;
                        _claim = grant.GrantId;
                        _battleConnection.SendProto(new global::ClaimBattleGrantReq { BattleId = _battleId, UnitId = _control.UnitId, GrantId = _claim });
                        RefreshCommandSelection();
                    }, 25);
                _grantLabels[grant.GrantId] = _control.AvailableGrants.Count == 1 ? "增益" : reward;
                StyleTool(button, "Blessing", grantWidth);
                _grantDetails[grant.GrantId] = button.transform.Find("Label").GetComponent<TMPro.TMP_Text>();
                _grantButtons.Add(button);
                chipX += grantWidth + gap;
            }
            var report = ReferenceControl(_choiceList, "BattleReport", "战报", chipX, 0, targetWidth, choiceHeight,
                () => { _showCombatLog = !_showCombatLog; LayoutBattleRecoveryControl(); }, 21);
            StyleTool(report, null, targetWidth);
            for (int line = 0; line < 3; line++)
                HudBlock(report.transform, "Line", 30, 22 + line * 10, line == 2 ? 24 : 32, 3, Ivory);
            _commandLayout = _control.Clone();
            LayoutBattleRecoveryControl();
            RefreshCommandSelection();
            // 新建的 Graphic 需要 Canvas 提交后才有可射线命中的绘制顺序。
            UnityEngine.Canvas.ForceUpdateCanvases();
        }

        private void RefreshCommandSelection()
        {
            if (_modeButton == null || _control == null) return;
            _modeButton.GetComponentInChildren<TMPro.TMP_Text>(true).text = _automatic ? "自动中" : "自动";
            _modeButton.image.color = _automatic ? UnityEngine.Color.white : new UnityEngine.Color(.84f, .86f, .80f);
            string nextSkill = _automatic ? NextAutomaticSkill() : null;
            for (int i = 0; i < _attackButtons.Count; i++)
            {
                var action = _roundActions[i];
                action.selected.SetActive(action.skill == nextSkill);
            }
            foreach (var entry in _targetButtons)
            {
                bool selected = entry.Key == _target;
                var button = entry.Value;
                button.GetComponentInChildren<TMPro.TMP_Text>(true).text = _targetButtons.Count == 1 ? "锁定" : ReferenceUnitName(entry.Key);
                button.image.color = selected ? UnityEngine.Color.white : new UnityEngine.Color(.72f, .78f, .73f);
                button.transform.Find("Selected").gameObject.SetActive(selected);
            }
            foreach (var grant in _grantButtons) grant.interactable = _claim == null;
            foreach (var entry in _grantDetails)
                entry.Value.text = _claim == entry.Key ? "领取中" : _claim != null ? "等待" : _grantLabels[entry.Key];
            UpdateCommandState(UnityEngine.Time.realtimeSinceStartupAsDouble);
        }

        private static void MakeScrollable(UnityEngine.RectTransform viewport, UnityEngine.RectTransform content,
            bool vertical, float offset)
        {
            var hit = viewport.gameObject.AddComponent<UnityEngine.UI.Image>();
            hit.color = new UnityEngine.Color(.07f, .12f, .14f, .4f);
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.vertical = vertical;
            scroll.horizontal = !vertical;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45f;
            content.anchoredPosition = vertical
                ? new UnityEngine.Vector2(0, UnityEngine.Mathf.Clamp(offset, 0, content.rect.height - viewport.rect.height))
                : new UnityEngine.Vector2(-UnityEngine.Mathf.Clamp(offset, 0, content.rect.width - viewport.rect.width), 0);
        }

        private const int PendingBattleMessageLimit = 8192;
        private readonly Queue<Action> _pendingBattleMessages = new Queue<Action>();
        private bool _awaitingStartAck;
        private bool _startAckAccepted;
        private bool _battleResponseRejected;

        private void BeginBattleResponseGate()
        {
            _pendingBattleMessages.Clear();
            _awaitingStartAck = true;
            _startAckAccepted = false;
            _battleResponseRejected = false;
        }

        private void CloseBattleResponseGate()
        {
            _pendingBattleMessages.Clear();
            _awaitingStartAck = false;
            _startAckAccepted = false;
            _battleResponseRejected = true;
        }

        private bool BufferUntilStartAck(Action replay)
        {
            if (_battleResponseRejected) return true;
            if (_startAckAccepted) return false;
            if (!_awaitingStartAck) return true;
            if (_pendingBattleMessages.Count >= PendingBattleMessageLimit)
            {
                FailBattleResponse("待确认的战斗数据过多，请重新挑战", "同步失败");
                return true;
            }
            _pendingBattleMessages.Enqueue(replay);
            return true;
        }

        private void AcceptBattleResponse()
        {
            _awaitingStartAck = false;
            _startAckAccepted = true;
            while (_pendingBattleMessages.Count > 0 && !_battleResponseRejected)
                _pendingBattleMessages.Dequeue().Invoke();
        }

        private void FailBattleResponse(string message, string title)
        {
            CloseBattleResponseGate();
            CancelBattleCreateTimeout();
            _canBeginBattle = true;
            AppendReferenceLog(title + " · " + message);
            ShowBattleRecoveryControl(returnToLogin: false);
            ClearFailedBattleCreation();
        }
    }
}
