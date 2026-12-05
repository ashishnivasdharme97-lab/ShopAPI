namespace ShopAPI.Models
{
    public class Category : IStoreScoped
    {
        public int Id { get; set; }

        public int StoreId { get; set; }

        public string CategoryName { get; set; } = string.Empty;

            public string? CategoryImage { get; set; }


        public ICollection<Product> Products { get; set; }
            = new List<Product>();
    }
}