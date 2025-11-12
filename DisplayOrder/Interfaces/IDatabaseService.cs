using DisplayOrder.Models;

namespace DisplayOrder.Interfaces
{
    public interface IDatabaseService
    {

        List<OrderModel> GetOrdersDB(string language);
        int PostOrdersDB(POST_OrderModel order);
        void PostOrdersDB(POST_OrderModel order, string orderNumber);
        void UpdateOrderDB(UpdateRequestModel update, string language);
        Dictionary<string, string> GetItemNames(List<string> ids, string language);

    }
}