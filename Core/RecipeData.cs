using System.Collections.Generic;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal sealed class IngredientData : IIngredient
    {
        public TechType techType { get; private set; }
        public int amount { get; private set; }
        internal IngredientData(TechType type, int count) { techType = type; amount = count; }
    }

    internal sealed class RecipeData : ITechData
    {
        internal readonly List<IngredientData> Ingredients = new List<IngredientData>();
        internal readonly List<TechType> Linked = new List<TechType>();
        public int craftAmount { get; private set; }
        public int ingredientCount { get { return Ingredients.Count; } }
        public int linkedItemCount { get { return Linked.Count; } }
        internal RecipeData(int amount) { craftAmount = amount; }
        public IIngredient GetIngredient(int index) { return Ingredients[index]; }
        public TechType GetLinkedItem(int index) { return Linked[index]; }
    }
}
