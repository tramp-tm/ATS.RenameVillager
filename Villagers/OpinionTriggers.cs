using System;
using System.Collections.Generic;
using Eremite.Characters.Villagers;
using Eremite.Services;
using UniRx;
using UnityEngine;

namespace ATS.RenameVillager;

internal sealed class OpinionTriggers(System.Random random)
{
    private const float _sampleInterval = 2f;
    private const int _sharpChange = 8;
    private const double _seasonMultiplier = 0.25;
    private Dictionary<Villager, int> _previous = new(), _current = new();
    private IDisposable _subscription;
    private int? _seasonFrame;
    private float _nextSample;
    private Type _monitorFailure;
    private Type _newsFailure;

    private static bool Enabled => Plugin.InSettlement && PluginConfig.ShowOpinion.Value
        && PluginConfig.OpinionThreshold.Value > 0 && OpinionsManager.HasAnyOpinions;

    private static bool Eligible(Villager v) => Plugin.Owns(v) && v.state != null && v.raceModel
        && !string.IsNullOrWhiteSpace(v.externalName);

    internal void Update(Dictionary<int, Villager> roster)
    {
        try
        {
            if (!Enabled)
            {
                if (_subscription != null) Reset();
                return;
            }
            _subscription ??= Serviceable.CalendarService.OnSeasonChanged.Subscribe(_ => _seasonFrame = Time.frameCount);
            // Weather modifiers are refreshed by another listener in the same frame.
            // Wait for a frame, not simulation time: the season may trigger autopause.
            if (_seasonFrame == Time.frameCount) return;
            var now = Serviceable.GameTimeService.Time;
            var season = _seasonFrame.HasValue;
            if (!season && now < _nextSample) return;
            _seasonFrame = null;
            _nextSample = now + _sampleInterval;

            // Reuse both snapshots and drop departed or unnamed residents each pass.
            _current.Clear();
            foreach (var v in roster.Values)
                if (Eligible(v)) _current[v] = VillagerEntry.Resolve(v);

            foreach (var pair in _current)
            {
                var sharp = _previous.TryGetValue(pair.Key, out var previous)
                    && Math.Abs(pair.Value - previous) >= _sharpChange;
                if (sharp || season) TrySpeak(pair.Key, pair.Value, seasonalOnly: !sharp);
            }
            (_previous, _current) = (_current, _previous);
            _monitorFailure = null;
        }
        catch (Exception error) { Plugin.ReportFailure(ref _monitorFailure, error); }
    }

    internal void TrySpeak(Villager v, int? resolve = null, bool seasonalOnly = false)
    {
        try
        {
            if (!Enabled || !Eligible(v)) return;
            var chance = PluginConfig.OpinionThreshold.Value * (seasonalOnly ? _seasonMultiplier : 1);
            if (random.NextDouble() * 100 >= chance) return;
            var service = Serviceable.ResolveService;
            if (service == null || Serviceable.NewsService == null) return;
            var name = v.externalName;
            var message = OpinionsManager.GetRandomOpinion(name, resolve ?? VillagerEntry.Resolve(v),
                service.GetMinResolveForReputation(v.Race), random);
            if (message == null) return;
            Serviceable.NewsService.PublishNews(OpinionsManager.Preview(message, name.Length), message);
            _newsFailure = null;
        }
        catch (Exception error) { Plugin.ReportFailure(ref _newsFailure, error); }
    }

    internal void Reset()
    {
        var subscription = _subscription;
        _subscription = null;
        _seasonFrame = null;
        _nextSample = 0;
        _previous.Clear();
        _current.Clear();
        _newsFailure = _monitorFailure = null;
        try { subscription?.Dispose(); }
        catch (Exception error) { Plugin.LogError(error); }
    }
}
