using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Models.Artes;
using GameLibrary.Models.Fighter;

namespace GameMaker.UX.Models.ActorsPage;

/*
 * one row of an actor's arte list: the arte and the level it's learned at
 */
public class ActorArteModel(LevelArte levelArte, ObservableCollection<Arte> artes, Action<ActorArteModel> remove)
{
    #region Properties

    public LevelArte LevelArte => levelArte;

    public ObservableCollection<Arte> Artes => artes;

    #endregion

    #region Commands

    public RelayCommand RemoveCommand => new(() => remove(this));

    #endregion
}
